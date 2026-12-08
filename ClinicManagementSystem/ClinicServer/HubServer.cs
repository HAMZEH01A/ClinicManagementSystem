using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ClinicShared;
using Microsoft.Data.SqlClient;

namespace ClinicServer
{
    /// <summary>A snapshot of one connected client, safe to hand to the UI thread.</summary>
    internal sealed class ClientRow
    {
        public int Id;
        public string Name, Role, Endpoint;
        public DateTime ConnectedAt;
        public long In, Out;
    }

    /// <summary>A snapshot of the server's counters, taken by the monitor thread once a second.</summary>
    internal sealed class ServerStats
    {
        public bool Running;
        public TimeSpan Uptime;
        public long TotalConnections, MessagesIn, MessagesOut;
        public List<ClientRow> Clients = new List<ClientRow>();
    }

    /// <summary>
    /// The Clinic Live Communication Hub: a multi-client TCP server (no UI code here).
    ///
    ///   Accept loop      while (!token.IsCancellationRequested) await AcceptTcpClientAsync(token)
    ///   Per client       a ClientSession + its own receive loop: _ = Task.Run(() => HandleClientAsync(...)),
    ///                    so a slow or silent terminal never holds up the others.
    ///   Shared list      _clients is touched by the accept loop, every client task and the UI, so every
    ///                    add / remove / snapshot happens under lock (_clientsLock). Sending happens on a
    ///                    snapshot OUTSIDE the lock, so a slow socket can't block everyone else.
    ///   Broadcast        snapshot under lock → Task.WhenAll(sends); a failed send removes only that client.
    ///   Stop             cancel the token, stop the listener (frees the port), BYE + close every client,
    ///                    then wait for all receive tasks to finish. Start again works afterwards.
    ///
    /// Events are raised on thread-pool threads; the form marshals them to its UI thread.
    /// </summary>
    internal sealed class HubServer
    {
        private static readonly TimeSpan HelloTimeout = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan ByeTimeout = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan StopWaitLimit = TimeSpan.FromSeconds(3);
        private const int MaxNameLength = 60;
        private const int MaxTextLength = 500;

        private readonly object _clientsLock = new object();
        private readonly List<ClientSession> _clients = new List<ClientSession>();
        private readonly QueueStatusRepository _db = new QueueStatusRepository();

        private TcpListener _listener;
        private CancellationTokenSource _cts;
        private Task _acceptTask;
        private DateTime _startedUtc;
        private bool _stopping;   // read/written under _clientsLock
        private long _totalConnections, _messagesIn, _messagesOut;

        /// <summary>(event name, details): Server Started, Client Connected, Message Received, Error, ...</summary>
        public event Action<string, string> Log;

        /// <summary>A client joined, identified itself or left.</summary>
        public event Action ClientsChanged;

        public bool IsRunning => _listener != null;
        public IPEndPoint ListeningOn { get; private set; }

        // ── Start ─────────────────────────────────────────────────────────────
        /// <summary>
        /// Binds and starts listening. Throws SocketException (e.g. AddressAlreadyInUse) and leaves the
        /// server stopped. Call from the UI thread only (Start/Stop are never concurrent).
        /// </summary>
        public void Start(IPAddress address, int port)
        {
            if (IsRunning) throw new InvalidOperationException("The server is already running.");

            // Exclusive: no other socket may share this address/port while we own it.
            var listener = new TcpListener(address, port) { ExclusiveAddressUse = true };
            try
            {
                listener.Start();
            }
            catch (SocketException)
            {
                listener.Stop();   // release anything partly allocated; the caller reports the error
                throw;
            }

            lock (_clientsLock) _stopping = false;
            Interlocked.Exchange(ref _totalConnections, 0);
            Interlocked.Exchange(ref _messagesIn, 0);
            Interlocked.Exchange(ref _messagesOut, 0);
            _startedUtc = DateTime.UtcNow;
            _listener = listener;
            ListeningOn = (IPEndPoint)listener.LocalEndpoint;
            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;

            RaiseLog("Server Started", $"Bound to {address}:{port}");
            RaiseLog("Listening", $"Waiting for terminals on {ListeningOn}");
            _acceptTask = Task.Run(() => AcceptLoopAsync(listener, token));
        }

        private async Task AcceptLoopAsync(TcpListener listener, CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                TcpClient tcp;
                try
                {
                    tcp = await listener.AcceptTcpClientAsync(token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) { break; }
                catch (ObjectDisposedException)     { break; }   // listener stopped
                catch (SocketException) when (token.IsCancellationRequested) { break; }
                catch (SocketException ex)
                {
                    RaiseLog("Error", "Accept failed: " + ex.Message);   // e.g. a connection reset before it was accepted
                    continue;
                }

                ClientSession session;
                try
                {
                    session = new ClientSession(tcp);
                }
                catch (Exception ex) when (ex is SocketException || ex is InvalidOperationException || ex is ObjectDisposedException)
                {
                    RaiseLog("Error", "Could not set up the new connection: " + ex.Message);
                    tcp.Dispose();
                    continue;
                }

                bool added;
                lock (_clientsLock)
                {
                    added = !_stopping;          // Stop may be running right now: don't add to a list it already cleared
                    if (added) _clients.Add(session);
                }
                if (!added) { session.Close(); break; }

                Interlocked.Increment(ref _totalConnections);
                RaiseLog("Client Connected", session.Endpoint);
                RaiseClientsChanged();

                // Each client gets its own independent receive loop on the thread pool.
                session.ReceiveTask = Task.Run(() => HandleClientAsync(session, token));
            }
        }

        // ── Per-client receive loop ───────────────────────────────────────────
        private async Task HandleClientAsync(ClientSession session, CancellationToken token)
        {
            string reason = "connection closed";
            try
            {
                while (!token.IsCancellationRequested)
                {
                    ClinicMessage msg;
                    try
                    {
                        if (!session.IsIdentified)
                        {
                            // A connection must say HELLO within 10 s, so idle sockets don't pile up.
                            using (var helloCts = CancellationTokenSource.CreateLinkedTokenSource(token))
                            {
                                helloCts.CancelAfter(HelloTimeout);
                                msg = await ClinicProtocol.ReadMessageAsync(session.Stream, helloCts.Token).ConfigureAwait(false);
                            }
                        }
                        else
                        {
                            msg = await ClinicProtocol.ReadMessageAsync(session.Stream, token).ConfigureAwait(false);
                        }
                    }
                    catch (OperationCanceledException) when (!token.IsCancellationRequested)
                    {
                        reason = $"no HELLO within {HelloTimeout.TotalSeconds:0} s";
                        break;
                    }
                    catch (JsonException ex)
                    {
                        // Frame complete but JSON broken: the stream is still in sync, so answer and keep going.
                        RaiseLog("Error", $"Malformed message from {session.DisplayName}: {ex.Message}");
                        await SendAsync(session, new ClinicMessage(MessageTypes.Error, "Malformed message.")).ConfigureAwait(false);
                        continue;
                    }

                    if (msg == null)   // ReadAsync returned 0: the terminal closed its socket
                    {
                        reason = "closed by the terminal";
                        break;
                    }

                    session.CountIn();
                    Interlocked.Increment(ref _messagesIn);
                    RaiseLog("Message Received", $"{session.DisplayName}: {msg.Describe()}");

                    if (msg.Type == MessageTypes.Bye)
                    {
                        reason = "said BYE";
                        break;
                    }
                    await HandleMessageAsync(session, msg, token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) { reason = "server stopping"; }
            catch (ObjectDisposedException)    { reason = "connection closed"; }
            catch (IOException ex)             { reason = "connection lost: " + (ex.InnerException?.Message ?? ex.Message); }
            catch (SocketException ex)         { reason = "socket error: " + ex.Message; }
            catch (InvalidDataException ex)    { reason = "protocol error: " + ex.Message; }
            catch (Exception ex)
            {
                Debug.WriteLine("[HubServer] unexpected client error: " + ex);
                reason = "unexpected error: " + ex.Message;
                RaiseLog("Error", $"{session.DisplayName}: {ex.Message}");
            }
            finally
            {
                RemoveClient(session, reason);   // only this client; the others are unaffected
            }
        }

        // ── Message handling ──────────────────────────────────────────────────
        private async Task HandleMessageAsync(ClientSession session, ClinicMessage msg, CancellationToken token)
        {
            if (msg.Type == MessageTypes.Hello)
            {
                await HandleHelloAsync(session, msg).ConfigureAwait(false);
                return;
            }
            if (!session.IsIdentified)
            {
                await Reply(session, msg, MessageTypes.Error, "Send HELLO (name and role) first.").ConfigureAwait(false);
                return;
            }

            switch (msg.Type)
            {
                case MessageTypes.CallPatient:
                {
                    if (session.Role != TerminalRoles.Reception)
                    {
                        await Reply(session, msg, MessageTypes.Error, "Only a reception desk can call patients.").ConfigureAwait(false);
                        break;
                    }
                    if (string.IsNullOrWhiteSpace(msg.PatientName))
                    {
                        await Reply(session, msg, MessageTypes.Error, "CALL_PATIENT needs a patient name.").ConfigureAwait(false);
                        break;
                    }
                    int n = await BroadcastAsync(msg, exclude: session).ConfigureAwait(false);
                    RaiseLog("Broadcast", $"CALL_PATIENT {msg.TicketNo} {msg.PatientName} → {n} terminal(s)");
                    await Reply(session, msg, MessageTypes.Ack, $"Call sent to {n} terminal(s).").ConfigureAwait(false);
                    break;
                }

                case MessageTypes.ReadyForNext:
                {
                    if (session.Role != TerminalRoles.Doctor)
                    {
                        await Reply(session, msg, MessageTypes.Error, "Only a doctor terminal can send READY_FOR_NEXT.").ConfigureAwait(false);
                        break;
                    }
                    // Forward to the reception desks only.
                    int n = await BroadcastAsync(msg, exclude: session, filter: c => c.Role == TerminalRoles.Reception).ConfigureAwait(false);
                    RaiseLog("Broadcast", $"READY_FOR_NEXT from {session.Name} → {n} reception desk(s)");
                    if (n == 0)
                        await Reply(session, msg, MessageTypes.Error, "No reception desk is connected right now.").ConfigureAwait(false);
                    else
                        await Reply(session, msg, MessageTypes.Ack, $"Reception notified ({n} desk(s)).").ConfigureAwait(false);
                    break;
                }

                case MessageTypes.QueueStatus:
                {
                    ClinicMessage reply;
                    try
                    {
                        QueueStatus s = await _db.GetTodayAsync(token).ConfigureAwait(false);
                        reply = new ClinicMessage(MessageTypes.QueueStatusReply)
                        {
                            ReplyTo = msg.Id,
                            Data = new Dictionary<string, string>
                            {
                                [QueueStatusKeys.Date] = s.Date.ToString("yyyy-MM-dd"),
                                [QueueStatusKeys.Waiting] = s.Waiting.ToString(),
                                [QueueStatusKeys.InConsultation] = s.InConsultation.ToString(),
                                [QueueStatusKeys.Completed] = s.Completed.ToString()
                            }
                        };
                    }
                    catch (Exception ex) when (ex is SqlException || ex is InvalidOperationException)
                    {
                        RaiseLog("Error", "Queue status query failed: " + ex.Message);
                        reply = ClinicMessage.ReplyFor(msg, MessageTypes.Error, "The clinic database is not available right now.");
                    }
                    reply.From = "Server";
                    reply.Role = TerminalRoles.Server;
                    await SendAsync(session, reply, log: true).ConfigureAwait(false);
                    break;
                }

                case MessageTypes.Text:
                {
                    string text = (msg.Text ?? "").Trim();
                    if (text.Length == 0 || text.Length > MaxTextLength)
                    {
                        await Reply(session, msg, MessageTypes.Error, $"A message must be 1–{MaxTextLength} characters.").ConfigureAwait(false);
                        break;
                    }
                    msg.Text = text;
                    int n = await BroadcastAsync(msg, exclude: session).ConfigureAwait(false);
                    RaiseLog("Broadcast", $"TEXT from {session.Name} → {n} terminal(s)");
                    await Reply(session, msg, MessageTypes.Ack, $"Delivered to {n} terminal(s).").ConfigureAwait(false);
                    break;
                }

                case MessageTypes.Announcement:
                    await Reply(session, msg, MessageTypes.Error, "Only the server operator can send announcements.").ConfigureAwait(false);
                    break;

                default:
                    await Reply(session, msg, MessageTypes.Error, $"Unknown message type '{msg.Type}'.").ConfigureAwait(false);
                    break;
            }
        }

        private async Task HandleHelloAsync(ClientSession session, ClinicMessage msg)
        {
            string name = (msg.From ?? "").Trim();
            if (session.IsIdentified)
            {
                await Reply(session, msg, MessageTypes.Error, "Already identified on this connection.").ConfigureAwait(false);
                return;
            }
            if (name.Length == 0 || name.Length > MaxNameLength)
            {
                await Reply(session, msg, MessageTypes.Error, $"Terminal name must be 1–{MaxNameLength} characters.").ConfigureAwait(false);
                return;
            }
            if (!TerminalRoles.IsValid(msg.Role))
            {
                await Reply(session, msg, MessageTypes.Error, "Role must be Reception, Doctor or Display.").ConfigureAwait(false);
                return;
            }

            int online;
            lock (_clientsLock) online = _clients.Count(c => c.IsIdentified) + 1;   // + this terminal

            // WELCOME must be the first message the terminal receives (HubConnection.ConnectAsync expects it).
            // So it is sent while the session is still unidentified: broadcasts only target identified
            // sessions, so another thread's CLIENT_LIST or CALL_PATIENT cannot overtake it. Only then
            // does the session become a broadcast target, under the same lock the broadcasts snapshot with.
            await Reply(session, msg, MessageTypes.Welcome, $"Welcome, {name}. {online} terminal(s) online.").ConfigureAwait(false);
            lock (_clientsLock) session.Identify(name, msg.Role);
            RaiseLog("Client Identified", $"{session.DisplayName} as {session.Role}");
            RaiseClientsChanged();
            await BroadcastClientListAsync().ConfigureAwait(false);
        }

        // ── Sending ───────────────────────────────────────────────────────────
        private Task<bool> Reply(ClientSession session, ClinicMessage request, string type, string text)
        {
            ClinicMessage reply = ClinicMessage.ReplyFor(request, type, text);
            reply.From = "Server";
            reply.Role = TerminalRoles.Server;
            return SendAsync(session, reply, log: true);
        }

        /// <summary>
        /// Sends to one client. Never throws: a failure is logged and removes only that client.
        /// </summary>
        private async Task<bool> SendAsync(ClientSession session, ClinicMessage message, bool log = false)
        {
            try
            {
                using (var cts = new CancellationTokenSource(SendTimeout))   // a stuck client can't stall a broadcast forever
                    await session.SendAsync(message, cts.Token).ConfigureAwait(false);
                Interlocked.Increment(ref _messagesOut);
                if (log) RaiseLog("Message Sent", $"{message.Describe()} → {session.DisplayName}");
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is SocketException || ex is ObjectDisposedException ||
                                       ex is OperationCanceledException || ex is InvalidOperationException)
            {
                RaiseLog("Error", $"Send to {session.DisplayName} failed: {ex.Message}");
                RemoveClient(session, "send failed");
                return false;
            }
        }

        /// <summary>
        /// Sends to every identified client (optionally filtered, optionally excluding the sender).
        /// The list is copied under the lock; the sends run in parallel outside it.
        /// Returns how many clients received the message.
        /// </summary>
        public async Task<int> BroadcastAsync(ClinicMessage message, ClientSession exclude = null,
                                              Func<ClientSession, bool> filter = null)
        {
            ClientSession[] targets;
            lock (_clientsLock)
            {
                targets = _clients.Where(c => c.IsIdentified && c != exclude && (filter == null || filter(c))).ToArray();
            }
            if (targets.Length == 0) return 0;

            bool[] results = await Task.WhenAll(targets.Select(c => SendAsync(c, message))).ConfigureAwait(false);
            return results.Count(ok => ok);
        }

        /// <summary>Server operator's announcement to every terminal.</summary>
        public async Task<int> BroadcastAnnouncementAsync(string text)
        {
            var msg = new ClinicMessage(MessageTypes.Announcement, text) { From = "Server", Role = TerminalRoles.Server };
            int n = await BroadcastAsync(msg).ConfigureAwait(false);
            RaiseLog("Broadcast", $"ANNOUNCEMENT \"{text}\" → {n} terminal(s)");
            return n;
        }

        /// <summary>Server operator's announcement to one terminal (selected in the grid).</summary>
        public async Task<bool> SendAnnouncementToAsync(int clientId, string text)
        {
            ClientSession target;
            lock (_clientsLock) target = _clients.FirstOrDefault(c => c.Id == clientId && c.IsIdentified);
            if (target == null) return false;
            var msg = new ClinicMessage(MessageTypes.Announcement, text) { From = "Server", Role = TerminalRoles.Server };
            return await SendAsync(target, msg, log: true).ConfigureAwait(false);
        }

        private async Task BroadcastClientListAsync()
        {
            List<TerminalInfo> list;
            lock (_clientsLock)
            {
                if (_stopping) return;
                list = _clients.Where(c => c.IsIdentified).Select(c => c.ToTerminalInfo()).ToList();
            }
            var msg = new ClinicMessage(MessageTypes.ClientList) { From = "Server", Role = TerminalRoles.Server, Terminals = list };
            await BroadcastAsync(msg).ConfigureAwait(false);
        }

        // ── Removing clients ──────────────────────────────────────────────────
        private void RemoveClient(ClientSession session, string reason)
        {
            bool removed, stopping;
            lock (_clientsLock)
            {
                removed = _clients.Remove(session);
                stopping = _stopping;
            }
            if (!removed) return;   // already removed (by Stop, or by a failed send)

            session.Close();
            RaiseLog("Client Disconnected", $"{session.DisplayName}: {reason}");
            RaiseClientsChanged();
            if (!stopping && session.IsIdentified)
                _ = BroadcastClientListAsync();   // tell the others; it never throws (sends handle their own errors)
        }

        // ── Stop ──────────────────────────────────────────────────────────────
        /// <summary>
        /// Graceful shutdown: stop accepting, free the port, say BYE to and close every client,
        /// and wait (up to 3 s) for all background tasks to end. Safe to call when already stopped.
        /// </summary>
        public async Task StopAsync()
        {
            if (!IsRunning) return;

            ClientSession[] sessions;
            lock (_clientsLock)
            {
                _stopping = true;
                sessions = _clients.ToArray();
                _clients.Clear();
            }
            RaiseLog("Server Stopping", $"Closing {sessions.Length} connection(s)");

            _cts.Cancel();      // ends the accept loop and every receive loop
            _listener.Stop();   // closes the listening socket: the port is free again

            // BYE to everyone in parallel (best effort, 1 s each), then close the sockets.
            await Task.WhenAll(sessions.Select(SayByeAndCloseAsync)).ConfigureAwait(false);

            Task[] pending = sessions.Select(s => s.ReceiveTask).Where(t => t != null)
                                     .Append(_acceptTask ?? Task.CompletedTask).ToArray();
            Task all = Task.WhenAll(pending);
            if (await Task.WhenAny(all, Task.Delay(StopWaitLimit)).ConfigureAwait(false) != all)
                RaiseLog("Error", "Some connection tasks did not finish within 3 s.");

            _cts.Dispose();
            _cts = null;
            _listener = null;
            _acceptTask = null;
            ListeningOn = null;
            RaiseLog("Server Stopped", "Port released, all connections closed");
            RaiseClientsChanged();
        }

        private async Task SayByeAndCloseAsync(ClientSession session)
        {
            try
            {
                var bye = new ClinicMessage(MessageTypes.Bye, "Server is shutting down") { From = "Server", Role = TerminalRoles.Server };
                using (var cts = new CancellationTokenSource(ByeTimeout))
                    await session.SendAsync(bye, cts.Token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException || ex is SocketException ||
                                       ex is ObjectDisposedException || ex is OperationCanceledException)
            {
                Debug.WriteLine($"[HubServer] BYE to {session.Endpoint} not sent: {ex.Message}");
            }
            finally
            {
                session.Close();
            }
        }

        // ── Stats (called from the monitor thread) ────────────────────────────
        public ServerStats GetStats()
        {
            var stats = new ServerStats
            {
                Running = IsRunning,
                Uptime = IsRunning ? DateTime.UtcNow - _startedUtc : TimeSpan.Zero,
                TotalConnections = Interlocked.Read(ref _totalConnections),
                MessagesIn = Interlocked.Read(ref _messagesIn),
                MessagesOut = Interlocked.Read(ref _messagesOut)
            };
            lock (_clientsLock)
            {
                foreach (ClientSession c in _clients)
                    stats.Clients.Add(new ClientRow
                    {
                        Id = c.Id, Name = c.Name, Role = c.Role, Endpoint = c.Endpoint,
                        ConnectedAt = c.ConnectedAt, In = c.MessagesIn, Out = c.MessagesOut
                    });
            }
            return stats;
        }

        // ── Events ────────────────────────────────────────────────────────────
        private void RaiseLog(string kind, string text)
        {
            try { Log?.Invoke(kind, text); }
            catch (Exception ex) { Debug.WriteLine("[HubServer] log handler failed: " + ex); }
        }

        private void RaiseClientsChanged()
        {
            try { ClientsChanged?.Invoke(); }
            catch (Exception ex) { Debug.WriteLine("[HubServer] ClientsChanged handler failed: " + ex); }
        }
    }
}
