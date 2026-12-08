using System;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using ClinicShared;

namespace ClinicManagementSystem.Services
{
    /// <summary>State of the reception desk's link to the ClinicServer hub (header pill).</summary>
    public enum HubLinkState { Offline, Connecting, Connected }

    /// <summary>
    /// The main app's RECEPTION CLIENT of the Clinic Live Communication Hub (ClinicServer).
    /// The app no longer listens on any port itself: it keeps ONE persistent connection to the hub
    /// (ClinicShared.HubConnection: HELLO/WELCOME, background receive loop, write lock), and when the
    /// hub is offline or goes away it retries every 5 seconds until the user logs out or closes the app.
    ///
    ///   Start(name)            starts the background connect / reconnect loop (Task.Run)
    ///   StopAsync()            cancels the loop, says BYE, closes the socket, waits for the loop to end
    ///   SendCallPatientAsync   CALL_PATIENT → the hub broadcasts it to every doctor room and display
    ///   SendNoteAsync          TEXT → forwarded to the other terminals (the "notify doctor" button)
    ///
    /// Events are raised on thread-pool threads; forms marshal them with UiThread.RunOnUi.
    /// The hub address is 127.0.0.1:5050 unless the CLINIC_HUB environment variable says otherwise
    /// (e.g. CLINIC_HUB=192.168.1.20:5050 when ClinicServer runs on another PC).
    /// </summary>
    public static class ClinicSocketService
    {
        private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(3);
        private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan ReplyTimeout = TimeSpan.FromSeconds(5);

        private static readonly object _sync = new object();
        private static CancellationTokenSource _cts;
        private static Task _loop;
        private static volatile HubConnection _conn;     // the live connection, or null
        private static volatile HubLinkState _state = HubLinkState.Offline;

        /// <summary>(state, text for the header pill). Raised on a thread-pool thread.</summary>
        public static event Action<HubLinkState, string> StateChanged;

        /// <summary>A message from the hub (READY_FOR_NEXT, ANNOUNCEMENT, ...). Raised on a thread-pool thread.</summary>
        public static event Action<ClinicMessage> MessageReceived;

        public static string Host { get; private set; } = "127.0.0.1";
        public static int Port { get; private set; } = ClinicProtocol.DefaultPort;
        public static HubLinkState State => _state;

        static ClinicSocketService()
        {
            string setting = Environment.GetEnvironmentVariable("CLINIC_HUB");
            if (string.IsNullOrWhiteSpace(setting)) return;
            string[] parts = setting.Trim().Split(':');
            if (parts[0].Length > 0) Host = parts[0];
            if (parts.Length > 1 && int.TryParse(parts[1], out int port) && port >= 1024 && port <= 65535) Port = port;
        }

        // ── Start / Stop ──────────────────────────────────────────────────────
        /// <summary>Starts connecting (and reconnecting) in the background. Safe to call twice.</summary>
        public static void Start(string terminalName)
        {
            lock (_sync)
            {
                if (_cts != null) return;
                _cts = new CancellationTokenSource();
                CancellationToken token = _cts.Token;
                _loop = Task.Run(() => RunAsync(terminalName, token));
            }
        }

        /// <summary>Disconnects cleanly (BYE) and stops reconnecting. Safe to call when not started.</summary>
        public static async Task StopAsync()
        {
            CancellationTokenSource cts;
            Task loop;
            lock (_sync)
            {
                cts = _cts;
                loop = _loop;
                _cts = null;
                _loop = null;
            }
            if (cts == null) return;

            // BYE first (while the socket is still open), then cancel: the cancel ends a pending connect
            // or the 5 s retry wait (which the loop enters after the connection ended).
            HubConnection conn = _conn;
            if (conn != null) await conn.DisconnectAsync();
            cts.Cancel();
            await loop;                                     // the loop handles all of its own exceptions
            cts.Dispose();
        }

        private static async Task RunAsync(string terminalName, CancellationToken token)
        {
            bool firstAttempt = true;
            while (!token.IsCancellationRequested)
            {
                SetState(HubLinkState.Connecting, firstAttempt ? "● Connecting to live alerts…" : "● Reconnecting…");
                var conn = new HubConnection();
                conn.MessageReceived += RaiseMessage;
                try
                {
                    await conn.ConnectAsync(Host, Port, terminalName, TerminalRoles.Reception, ConnectTimeout, token).ConfigureAwait(false);
                    _conn = conn;
                    SetState(HubLinkState.Connected, $"● Connected to {Host}:{Port}");

                    // Wait until the hub closes, the network fails or we stop. The registration covers a Stop
                    // that ran just before _conn was set (it couldn't say BYE, so close the socket here).
                    using (token.Register(() => conn.Dispose()))
                        await conn.Completion.ConfigureAwait(false);
                    _conn = null;
                    if (token.IsCancellationRequested) break;
                    SetState(HubLinkState.Offline, "● Offline – server closed the connection");
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    conn.Dispose();
                    break;
                }
                catch (Exception ex) when (ex is SocketException || ex is TimeoutException || ex is IOException ||
                                           ex is InvalidDataException || ex is HubRefusedException ||
                                           ex is ObjectDisposedException || ex is InvalidOperationException ||
                                           ex is ArgumentException)   // e.g. a malformed CLINIC_HUB host
                {
                    conn.Dispose();
                    Debug.WriteLine("[ClinicSocketService] hub not reachable: " + ex.Message);
                    SetState(HubLinkState.Offline, ex is SocketException se && se.SocketErrorCode == SocketError.ConnectionRefused
                        ? "● Offline – server not running"
                        : "● Offline – hub not reachable");
                }

                firstAttempt = false;
                try { await Task.Delay(RetryDelay, token).ConfigureAwait(false); }   // cancellable wait between attempts
                catch (OperationCanceledException) { break; }
            }
            _conn = null;
            SetState(HubLinkState.Offline, "● Live alerts off");
        }

        // ── Sending ───────────────────────────────────────────────────────────
        /// <summary>
        /// Announces a call to every terminal. Never throws: returns (false, reason) when the hub is
        /// offline or refuses, so the queue keeps working without the alert.
        /// </summary>
        public static Task<(bool ok, string info)> SendCallPatientAsync(string ticketNo, string patientName,
                                                                         string doctorName, string room) =>
            RequestAsync(new ClinicMessage(MessageTypes.CallPatient)
            {
                TicketNo = ticketNo, PatientName = patientName, DoctorName = doctorName, Room = room
            });

        /// <summary>A short note to the doctor-room terminals (the Waiting Queue's "notify" button).</summary>
        public static Task<(bool ok, string info)> SendNoteAsync(string text, string doctorName) =>
            RequestAsync(new ClinicMessage(MessageTypes.Text, text) { DoctorName = doctorName });

        private static async Task<(bool ok, string info)> RequestAsync(ClinicMessage message)
        {
            HubConnection conn = _conn;
            if (conn == null || !conn.IsConnected)
                return (false, $"the live-alert server is offline ({Host}:{Port}).");
            try
            {
                ClinicMessage reply = await conn.RequestAsync(message, ReplyTimeout).ConfigureAwait(false);
                return reply.Type == MessageTypes.Error ? (false, reply.Text) : (true, reply.Text);
            }
            catch (TimeoutException)
            {
                return (false, "the live-alert server did not answer in time.");
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidOperationException || ex is SocketException)
            {
                return (false, "the connection to the live-alert server was lost.");
            }
        }

        // ── Events ────────────────────────────────────────────────────────────
        private static void SetState(HubLinkState state, string text)
        {
            _state = state;
            try { StateChanged?.Invoke(state, text); }
            catch (Exception ex) { Debug.WriteLine("[ClinicSocketService] StateChanged handler failed: " + ex); }
        }

        private static void RaiseMessage(ClinicMessage msg)
        {
            try { MessageReceived?.Invoke(msg); }
            catch (Exception ex) { Debug.WriteLine("[ClinicSocketService] MessageReceived handler failed: " + ex); }
        }
    }
}
