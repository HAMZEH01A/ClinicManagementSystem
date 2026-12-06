using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ClinicManagementSystem.Services
{
    /// <summary>
    /// A message travelling over the clinic's local TCP channel.
    /// Wire format (one line, UTF-8):  TYPE|TicketNo|PatientName|DoctorName
    /// </summary>
    public class ClinicMessage
    {
        public const string CallPatient  = "CALL_PATIENT";
        public const string NotifyDoctor = "NOTIFY_DOCTOR";

        public string Type        { get; set; }
        public string TicketNo    { get; set; }
        public string PatientName { get; set; }
        public string DoctorName  { get; set; }

        public ClinicMessage() { }

        public ClinicMessage(string type, string ticketNo, string patientName, string doctorName)
        {
            Type        = type;
            TicketNo    = ticketNo;
            PatientName = patientName;
            DoctorName  = doctorName;
        }

        /// <summary>Strips the delimiter and line breaks so a name can never break the protocol.</summary>
        private static string Clean(string s) =>
            (s ?? string.Empty).Replace("|", "/").Replace("\r", " ").Replace("\n", " ").Trim();

        public string ToWire() =>
            $"{Clean(Type)}|{Clean(TicketNo)}|{Clean(PatientName)}|{Clean(DoctorName)}";

        public static bool TryParse(string line, out ClinicMessage message)
        {
            message = null;
            if (string.IsNullOrWhiteSpace(line)) return false;

            string[] parts = line.Trim().Split('|');
            if (parts.Length != 4) return false;
            if (parts[0] != CallPatient && parts[0] != NotifyDoctor) return false;

            message = new ClinicMessage(parts[0], parts[1], parts[2], parts[3]);
            return true;
        }

        /// <summary>Human-readable banner text for the UI.</summary>
        public string ToBannerText()
        {
            string ticket = string.IsNullOrEmpty(TicketNo) ? "" : $"Ticket {TicketNo}: ";
            return Type == CallPatient
                ? $"Now Calling {ticket}{PatientName} to {DoctorName}'s Room"
                : $"Reception alert for {DoctorName}: {ticket}{PatientName} is waiting";
        }
    }

    /// <summary>
    /// Local client-server notification channel over 127.0.0.1 using TcpListener / TcpClient.
    /// The server runs on a background Task (AcceptTcpClientAsync + CancellationTokenSource) for the
    /// lifetime of FrmMain; the client side is used by the Waiting Queue to announce patient calls.
    /// </summary>
    public static class ClinicSocketService
    {
        public const int DefaultPort = 5050;
        private static readonly IPAddress Host = IPAddress.Loopback;
        private static readonly TimeSpan ClientTimeout = TimeSpan.FromSeconds(3);

        private static readonly object _sync = new object();
        private static TcpListener _listener;
        private static CancellationTokenSource _cts;
        private static Task _acceptLoop;

        /// <summary>Raised on a thread-pool thread. UI subscribers must marshal with BeginInvoke.</summary>
        public static event Action<ClinicMessage> MessageReceived;

        /// <summary>Raised on a thread-pool thread when the server hits a non-fatal error.</summary>
        public static event Action<string> ServerError;

        public static int Port { get; private set; } = DefaultPort;

        public static bool IsRunning
        {
            get { lock (_sync) return _listener != null; }
        }

        // ── Server ────────────────────────────────────────────────────────────
        /// <summary>
        /// Starts listening. Safe to call repeatedly. Returns false (with a reason) if the port is busy,
        /// e.g. when a second copy of the app is already running; the app keeps working without alerts.
        /// </summary>
        public static bool Start(out string error, int port = DefaultPort)
        {
            error = null;
            lock (_sync)
            {
                if (_listener != null) return true;

                var listener = new TcpListener(Host, port);
                try
                {
                    // Exclusive use: never silently share the port with another process.
                    listener.ExclusiveAddressUse = true;
                    listener.Start();
                }
                catch (SocketException ex)
                {
                    try { listener.Stop(); } catch (Exception stopEx) { System.Diagnostics.Debug.WriteLine("[Socket] stop after failed start: " + stopEx.Message); }
                    error = ex.SocketErrorCode == SocketError.AddressAlreadyInUse
                        ? $"Port {port} is already in use (is another copy of the app open?)."
                        : $"Could not start notification server: {ex.Message}";
                    return false;
                }

                Port = port;
                _listener = listener;
                _cts = new CancellationTokenSource();
                CancellationToken token = _cts.Token;
                _acceptLoop = Task.Run(() => AcceptLoopAsync(listener, token));
                return true;
            }
        }

        /// <summary>Stops the server and releases the port. Safe to call repeatedly.</summary>
        public static void Stop()
        {
            TcpListener listener;
            CancellationTokenSource cts;
            lock (_sync)
            {
                listener = _listener;
                cts = _cts;
                _listener = null;
                _cts = null;
                _acceptLoop = null;
            }

            if (listener == null) return;

            try { cts?.Cancel(); } catch (ObjectDisposedException ex) { System.Diagnostics.Debug.WriteLine("[Socket] cancel on shutdown: " + ex.Message); }
            try { listener.Stop(); } catch (SocketException ex) { System.Diagnostics.Debug.WriteLine("[Socket] stop on shutdown: " + ex.Message); }   // closes the socket -> frees the port
            // The CTS is deliberately not disposed here: in-flight handlers may still be linking to its
            // token. It holds no unmanaged resources once cancelled, so the GC reclaims it safely.
        }

        private static async Task AcceptLoopAsync(TcpListener listener, CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    client = await listener.AcceptTcpClientAsync(token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) { break; }
                catch (ObjectDisposedException)     { break; }
                catch (InvalidOperationException)   { break; }   // listener stopped
                catch (SocketException ex)
                {
                    if (token.IsCancellationRequested) break;
                    RaiseError("Accept failed: " + ex.Message);
                    continue;
                }

                // Each connection is handled independently so a slow client never blocks the loop.
                _ = Task.Run(() => HandleClientAsync(client, token));
            }
        }

        private static async Task HandleClientAsync(TcpClient client, CancellationToken serverToken)
        {
            using (client)
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(serverToken))
            {
                timeout.CancelAfter(ClientTimeout);
                try
                {
                    NetworkStream stream = client.GetStream();
                    using (var reader = new StreamReader(stream, Encoding.UTF8, false, 1024, leaveOpen: true))
                    using (var writer = new StreamWriter(stream, new UTF8Encoding(false), 1024, leaveOpen: true) { AutoFlush = true })
                    {
                        string line = await reader.ReadLineAsync(timeout.Token).ConfigureAwait(false);

                        if (ClinicMessage.TryParse(line, out ClinicMessage msg))
                        {
                            await writer.WriteLineAsync("ACK".AsMemory(), timeout.Token).ConfigureAwait(false);
                            RaiseMessage(msg);
                        }
                        else
                        {
                            await writer.WriteLineAsync("ERR".AsMemory(), timeout.Token).ConfigureAwait(false);
                        }
                    }
                }
                catch (OperationCanceledException ex) { System.Diagnostics.Debug.WriteLine("[Socket] client timed out or server stopping: " + ex.Message); }
                catch (IOException ex)            { RaiseError("Connection dropped: " + ex.Message); }
                catch (SocketException ex)        { RaiseError("Socket error: " + ex.Message); }
                catch (ObjectDisposedException ex) { System.Diagnostics.Debug.WriteLine("[Socket] server stopping: " + ex.Message); }
            }
        }

        private static void RaiseMessage(ClinicMessage msg)
        {
            // Isolate subscriber exceptions so one faulty handler can't kill the connection handler.
            Action<ClinicMessage> handlers = MessageReceived;
            if (handlers == null) return;
            foreach (Action<ClinicMessage> h in handlers.GetInvocationList())
            {
                try { h(msg); }
                catch (Exception ex) { RaiseError("Notification handler failed: " + ex.Message); }
            }
        }

        private static void RaiseError(string message)
        {
            try { ServerError?.Invoke(message); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("[Socket] error handler threw: " + ex.Message); }   // never let error reporting throw
        }

        // ── Client ────────────────────────────────────────────────────────────
        /// <summary>
        /// Sends one message to the local server and waits for its ACK.
        /// Returns (true, null) on success or (false, reason) on any network failure; never throws.
        /// </summary>
        public static async Task<(bool ok, string error)> SendAsync(ClinicMessage message)
        {
            if (message == null) return (false, "No message to send.");

            using (var cts = new CancellationTokenSource(ClientTimeout))
            using (var client = new TcpClient())
            {
                try
                {
                    await client.ConnectAsync(Host, Port, cts.Token).ConfigureAwait(false);

                    NetworkStream stream = client.GetStream();
                    using (var writer = new StreamWriter(stream, new UTF8Encoding(false), 1024, leaveOpen: true) { AutoFlush = true })
                    using (var reader = new StreamReader(stream, Encoding.UTF8, false, 1024, leaveOpen: true))
                    {
                        await writer.WriteLineAsync(message.ToWire().AsMemory(), cts.Token).ConfigureAwait(false);
                        string reply = await reader.ReadLineAsync(cts.Token).ConfigureAwait(false);

                        return reply == "ACK"
                            ? (true, null)
                            : (false, "Server rejected the message.");
                    }
                }
                catch (OperationCanceledException)
                {
                    return (false, "Notification server did not respond in time.");
                }
                catch (SocketException ex)
                {
                    return (false, ex.SocketErrorCode == SocketError.ConnectionRefused
                        ? $"Notification server is not running on port {Port}."
                        : "Network error: " + ex.Message);
                }
                catch (IOException ex)
                {
                    return (false, "Connection lost: " + ex.Message);
                }
            }
        }
    }
}
