using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace ClinicShared
{
    /// <summary>The server answered our HELLO with ERROR (e.g. invalid name or role).</summary>
    public class HubRefusedException : Exception
    {
        public HubRefusedException(string message) : base(message) { }
    }

    /// <summary>
    /// Client side of ONE persistent connection to the ClinicServer hub, shared by the ClinicClient
    /// terminal and the main app's reception desk.
    ///
    ///   ConnectAsync     TcpClient.ConnectAsync with a timeout, then HELLO → WELCOME handshake.
    ///   receive loop     one background Task reads frames until the server closes the connection
    ///                    (ReadMessageAsync returns null), the network fails (IOException) or we disconnect.
    ///   SendAsync        writes go through a SemaphoreSlim, so two clicks can never interleave frames.
    ///   RequestAsync     send + wait for the reply whose ReplyTo matches our message Id (ACK / ERROR / data).
    ///   DisconnectAsync  BYE, cancel the loop, close the socket, wait for the loop to finish.
    ///
    /// One instance is used for one connection; create a new one to connect again.
    /// Events are raised on thread-pool threads: UI code must marshal to its UI thread.
    /// </summary>
    public sealed class HubConnection : IDisposable
    {
        private static readonly TimeSpan ByeTimeout = TimeSpan.FromSeconds(1);

        private readonly SemaphoreSlim _writeLock = new SemaphoreSlim(1, 1);
        private readonly ConcurrentDictionary<string, TaskCompletionSource<ClinicMessage>> _pending =
            new ConcurrentDictionary<string, TaskCompletionSource<ClinicMessage>>();

        private TcpClient _tcp;
        private NetworkStream _stream;
        private CancellationTokenSource _loopCts;
        private Task _receiveTask;
        private int _used;                  // 0 until ConnectAsync is called (Interlocked)
        private int _disconnectRaised;      // Disconnected fires once (Interlocked)
        private volatile bool _connected;
        private volatile bool _userClosing;

        /// <summary>A complete message arrived from the server (thread-pool thread).</summary>
        public event Action<ClinicMessage> MessageReceived;

        /// <summary>A message was written to the server (caller's thread).</summary>
        public event Action<ClinicMessage> MessageSent;

        /// <summary>The connection ended. Raised exactly once: (reason, true if we asked to disconnect).</summary>
        public event Action<string, bool> Disconnected;

        public string Name { get; private set; }
        public string Role { get; private set; }
        public string Host { get; private set; }
        public int Port { get; private set; }
        public string LocalEndpoint { get; private set; }

        public bool IsConnected => _connected;

        /// <summary>Completes when the receive loop has ended (the connection is over).</summary>
        public Task Completion => _receiveTask ?? Task.CompletedTask;

        // ── Connect ───────────────────────────────────────────────────────────
        /// <summary>
        /// Opens the TCP connection and performs the HELLO / WELCOME handshake, all within
        /// <paramref name="timeout"/>. Returns the server's WELCOME.
        /// Throws SocketException (refused / host not found), TimeoutException, HubRefusedException,
        /// IOException or InvalidDataException (the port is not a Clinic hub); the socket is closed on failure.
        /// </summary>
        public async Task<ClinicMessage> ConnectAsync(string host, int port, string name, string role,
                                                      TimeSpan timeout, CancellationToken ct)
        {
            if (Interlocked.Exchange(ref _used, 1) == 1)
                throw new InvalidOperationException("A HubConnection is used for one connection only; create a new one.");

            var tcp = new TcpClient { NoDelay = true };   // small messages: send immediately, don't batch
            using (var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                timeoutCts.CancelAfter(timeout);
                try
                {
                    await tcp.ConnectAsync(host, port, timeoutCts.Token).ConfigureAwait(false);
                    NetworkStream stream = tcp.GetStream();

                    var hello = new ClinicMessage(MessageTypes.Hello) { From = name, Role = role };
                    await ClinicProtocol.WriteMessageAsync(stream, hello, timeoutCts.Token).ConfigureAwait(false);

                    ClinicMessage reply = await ClinicProtocol.ReadMessageAsync(stream, timeoutCts.Token).ConfigureAwait(false);
                    if (reply == null)
                        throw new IOException("The server closed the connection during the handshake.");
                    if (reply.Type == MessageTypes.Error)
                        throw new HubRefusedException(reply.Text ?? "The server refused the connection.");
                    if (reply.Type != MessageTypes.Welcome)
                        throw new InvalidDataException($"Unexpected reply '{reply.Type}' to HELLO.");

                    _tcp = tcp;
                    _stream = stream;
                    Name = name;
                    Role = role;
                    Host = host;
                    Port = port;
                    LocalEndpoint = Describe(tcp.Client.LocalEndPoint);
                    _connected = true;

                    // The one continuous receive loop of this connection, on a thread-pool thread.
                    _loopCts = new CancellationTokenSource();
                    CancellationToken loopToken = _loopCts.Token;
                    _receiveTask = Task.Run(() => ReceiveLoopAsync(loopToken));
                    return reply;
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    tcp.Dispose();
                    throw new TimeoutException($"No answer from {host}:{port} within {timeout.TotalSeconds:0} seconds.");
                }
                catch (JsonException ex)
                {
                    tcp.Dispose();
                    throw new InvalidDataException($"{host}:{port} answered, but not with the Clinic hub protocol.", ex);
                }
                catch
                {
                    tcp.Dispose();   // never leave a half-open socket behind; the caller handles the exception
                    throw;
                }
            }
        }

        /// <summary>"127.0.0.1:61618" rather than "[::ffff:127.0.0.1]:61618" for a dual-mode socket.</summary>
        private static string Describe(System.Net.EndPoint ep)
        {
            if (ep is System.Net.IPEndPoint ip && ip.Address.IsIPv4MappedToIPv6)
                return new System.Net.IPEndPoint(ip.Address.MapToIPv4(), ip.Port).ToString();
            return ep?.ToString();
        }

        // ── Receive loop ──────────────────────────────────────────────────────
        private async Task ReceiveLoopAsync(CancellationToken token)
        {
            string reason = "Disconnected.";
            try
            {
                while (!token.IsCancellationRequested)
                {
                    ClinicMessage msg;
                    try
                    {
                        msg = await ClinicProtocol.ReadMessageAsync(_stream, token).ConfigureAwait(false);
                    }
                    catch (JsonException ex)
                    {
                        // The frame was complete, so the stream is still in sync: skip it and keep reading.
                        Debug.WriteLine("[HubConnection] malformed message skipped: " + ex.Message);
                        continue;
                    }

                    if (msg == null)   // ReadAsync returned 0 bytes: the server closed the socket
                    {
                        reason = "Server closed the connection.";
                        break;
                    }

                    CompletePending(msg);
                    Raise(msg);

                    if (msg.Type == MessageTypes.Bye)
                    {
                        reason = string.IsNullOrEmpty(msg.Text)
                            ? "Server closed the connection."
                            : "Server closed the connection: " + msg.Text;
                        break;
                    }
                }
            }
            catch (OperationCanceledException) { reason = "Disconnected."; }
            catch (ObjectDisposedException)    { reason = "Disconnected."; }
            catch (IOException ex)
            {
                reason = _userClosing ? "Disconnected." : "Connection lost: " + (ex.InnerException?.Message ?? ex.Message);
            }
            catch (SocketException ex)        { reason = "Connection lost: " + ex.Message; }
            catch (InvalidDataException ex)   { reason = "Protocol error, connection closed: " + ex.Message; }
            catch (Exception ex)
            {
                Debug.WriteLine("[HubConnection] unexpected receive error: " + ex);
                reason = "Unexpected error: " + ex.Message;
            }
            finally
            {
                _connected = false;
                CloseSocket();
                FailPending(reason);
                RaiseDisconnected(_userClosing ? "Disconnected." : reason, _userClosing);
            }
        }

        // ── Send ──────────────────────────────────────────────────────────────
        /// <summary>
        /// Sends one message. From/Role are filled in from this connection when empty.
        /// Throws InvalidOperationException when not connected, IOException when the write fails.
        /// </summary>
        public async Task SendAsync(ClinicMessage message, CancellationToken ct = default)
        {
            if (message == null) throw new ArgumentNullException(nameof(message));
            if (!_connected) throw new InvalidOperationException("Not connected to the server.");

            message.From ??= Name;
            message.Role ??= Role;

            // Only one writer at a time on this stream: two frames written concurrently could interleave
            // their bytes, and the server would read garbage lengths.
            await _writeLock.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                NetworkStream stream = _stream;
                if (stream == null || !_connected) throw new InvalidOperationException("Not connected to the server.");
                await ClinicProtocol.WriteMessageAsync(stream, message, ct).ConfigureAwait(false);
            }
            catch (ObjectDisposedException)
            {
                throw new IOException("The connection was closed while sending.");
            }
            finally
            {
                _writeLock.Release();
            }

            try { MessageSent?.Invoke(message); }
            catch (Exception ex) { Debug.WriteLine("[HubConnection] MessageSent handler failed: " + ex.Message); }
        }

        /// <summary>
        /// Sends a request and waits for the server's reply to it (ACK, ERROR or e.g. QUEUE_STATUS_REPLY).
        /// Throws TimeoutException when no reply comes in time, IOException when the connection ends first.
        /// </summary>
        public async Task<ClinicMessage> RequestAsync(ClinicMessage request, TimeSpan timeout, CancellationToken ct = default)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            var tcs = new TaskCompletionSource<ClinicMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
            _pending[request.Id] = tcs;
            try
            {
                await SendAsync(request, ct).ConfigureAwait(false);
                // WaitAsync throws TimeoutException after 'timeout' (and OperationCanceledException on ct).
                return await tcs.Task.WaitAsync(timeout, ct).ConfigureAwait(false);
            }
            finally
            {
                _pending.TryRemove(request.Id, out _);
            }
        }

        private void CompletePending(ClinicMessage msg)
        {
            if (!string.IsNullOrEmpty(msg.ReplyTo) && _pending.TryRemove(msg.ReplyTo, out var tcs))
                tcs.TrySetResult(msg);
        }

        private void FailPending(string reason)
        {
            foreach (var key in _pending.Keys)
                if (_pending.TryRemove(key, out var tcs))
                    tcs.TrySetException(new IOException(reason));
        }

        // ── Disconnect ────────────────────────────────────────────────────────
        /// <summary>Says BYE (best effort), stops the receive loop and closes the socket. Safe to call twice.</summary>
        public async Task DisconnectAsync()
        {
            if (_receiveTask == null) return;   // never connected
            _userClosing = true;

            if (_connected)
            {
                try
                {
                    using (var cts = new CancellationTokenSource(ByeTimeout))
                        await SendAsync(new ClinicMessage(MessageTypes.Bye, "Terminal disconnected"), cts.Token).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is IOException || ex is OperationCanceledException ||
                                           ex is InvalidOperationException || ex is SocketException)
                {
                    Debug.WriteLine("[HubConnection] BYE not sent: " + ex.Message);   // the server will see the close instead
                }
            }

            try { _loopCts?.Cancel(); }
            catch (ObjectDisposedException ex) { Debug.WriteLine("[HubConnection] cancel: " + ex.Message); }
            CloseSocket();                      // unblocks a ReadAsync that is waiting for data
            await _receiveTask.ConfigureAwait(false);   // the loop catches its own exceptions
        }

        private void CloseSocket()
        {
            try { _tcp?.Close(); }   // closes the NetworkStream and the socket
            catch (SocketException ex) { Debug.WriteLine("[HubConnection] close: " + ex.Message); }
        }

        // ── Events ────────────────────────────────────────────────────────────
        private void Raise(ClinicMessage msg)
        {
            Action<ClinicMessage> handlers = MessageReceived;
            if (handlers == null) return;
            foreach (Action<ClinicMessage> h in handlers.GetInvocationList())
            {
                // One faulty subscriber must not end the receive loop.
                try { h(msg); }
                catch (Exception ex) { Debug.WriteLine("[HubConnection] MessageReceived handler failed: " + ex); }
            }
        }

        private void RaiseDisconnected(string reason, bool byUser)
        {
            if (Interlocked.Exchange(ref _disconnectRaised, 1) == 1) return;
            try { Disconnected?.Invoke(reason, byUser); }
            catch (Exception ex) { Debug.WriteLine("[HubConnection] Disconnected handler failed: " + ex); }
        }

        /// <summary>
        /// Synchronous emergency close (e.g. process exit). Prefer DisconnectAsync.
        /// The SemaphoreSlim is not disposed on purpose: a send may still be waiting on it, and it holds
        /// no unmanaged resource unless its AvailableWaitHandle is used (it isn't).
        /// </summary>
        public void Dispose()
        {
            _userClosing = true;
            try { _loopCts?.Cancel(); }
            catch (ObjectDisposedException ex) { Debug.WriteLine("[HubConnection] dispose: " + ex.Message); }
            CloseSocket();
        }
    }
}
