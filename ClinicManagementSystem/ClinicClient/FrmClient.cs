using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using ClinicManagementSystem.UI;
using ClinicShared;

namespace ClinicClient
{
    /// <summary>
    /// A terminal of the Clinic Live Communication Hub: a doctor's room (can say "ready for next")
    /// or the waiting-room display. One persistent TCP connection per session (<see cref="HubConnection"/>);
    /// its receive loop runs on a background task and every UI update is marshalled to the UI thread.
    /// </summary>
    [DesignerCategory("")]   // built in code (no .Designer.cs)
    internal sealed class FrmClient : Form
    {
        private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan ReplyTimeout = TimeSpan.FromSeconds(10);
        private const int MaxHistory = 1000;

        private HubConnection _conn;                 // the established connection; null when disconnected
        private HubConnection _current;              // the connection events are accepted from (set before connecting)
        private CancellationTokenSource _connectCts; // lets Disconnect cancel a connect in progress
        private bool _connecting;
        private bool _closing;
        private ClinicMessage _nowCalling;           // latest CALL_PATIENT, drawn on the banner
        private int _flashTicks;
        private readonly System.Windows.Forms.Timer _flashTimer = new System.Windows.Forms.Timer { Interval = 250 };

        // Controls
        private Label lblStatusPill, lblQueueStatus, lblHint;
        private TextBox txtHost, txtName, txtMessage;
        private NumericUpDown nudPort;
        private ComboBox cmbRole;
        private Button btnConnect, btnDisconnect, btnReady, btnQueueStatus, btnSend;
        private ListBox lstHistory, lstTerminals;
        private Panel pnlNowCalling;

        public FrmClient(ClientOptions options)
        {
            Text = "Clinic Terminal";
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Background;
            Font = Theme.Body;
            AutoScaleMode = AutoScaleMode.None;   // sizes are DPI-scaled with Theme.S
            Size = new Size(Theme.S(this, 1160), Theme.S(this, 820));
            MinimumSize = new Size(Theme.S(this, 960), Theme.S(this, 720));
            DoubleBuffered = true;

            Theme.BatchLayout(BuildUi, this);
            NameControlsAfterFields();

            txtHost.Text = options.Host;
            nudPort.Value = Math.Min(nudPort.Maximum, Math.Max(nudPort.Minimum, options.Port));
            txtName.Text = options.Name;
            cmbRole.SelectedItem = options.Role == TerminalRoles.Display ? TerminalRoles.Display : TerminalRoles.Doctor;

            _flashTimer.Tick += (s, e) =>
            {
                if (--_flashTicks <= 0) _flashTimer.Stop();
                pnlNowCalling.Invalidate();
            };
            FormClosing += FrmClient_FormClosing;
            FormClosed += (s, e) => _flashTimer.Dispose();

            SetStatus("● Disconnected", Theme.ReadOnlyBg, Theme.TextMuted);
            UpdateControls();
        }

        // ── Thread-safe UI updates ────────────────────────────────────────────
        /// <summary>
        /// HubConnection raises its events on the thread-pool thread of its receive loop. Controls may only
        /// be touched on the UI thread, so: if InvokeRequired, queue the work with BeginInvoke; otherwise run it.
        /// </summary>
        private void OnUi(Action action)
        {
            if (IsDisposed || Disposing || !IsHandleCreated) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action(() => { if (!IsDisposed) action(); })); }
                catch (InvalidOperationException ex) { Debug.WriteLine("[FrmClient] UI update skipped: " + ex.Message); }
            }
            else
            {
                action();
            }
        }

        // ── Connect / Disconnect ──────────────────────────────────────────────
        private async void btnConnect_Click(object sender, EventArgs e)
        {
            if (_conn != null || _connecting)
            {
                MessageBox.Show("Already connected. Disconnect first.", "Connect", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string host = txtHost.Text.Trim();
            string name = txtName.Text.Trim();
            string role = cmbRole.SelectedItem as string;
            int port = (int)nudPort.Value;
            if (host.Length == 0) { Warn("Enter the server address (127.0.0.1 on this PC, or the server PC's IP).", txtHost); return; }
            if (host.Contains(' ')) { Warn("The server address can't contain spaces.", txtHost); return; }
            if (port < 1024 || port > 65535) { Warn("Port must be between 1024 and 65535.", nudPort); return; }
            if (name.Length == 0) { Warn("Enter a terminal name, e.g. \"Dr. Heba – Room 3\".", txtName); return; }
            if (name.Length > 60) { Warn("The terminal name can be at most 60 characters.", txtName); return; }
            if (!TerminalRoles.IsValid(role)) { Warn("Choose a role.", cmbRole); return; }

            var conn = new HubConnection();
            // Handlers check that the event belongs to the CURRENT connection: a late event from an old
            // connection (after Disconnect → Connect) must not change the new session's screen.
            // _current is set before connecting because the server's first CLIENT_LIST can reach the UI
            // queue before the code after 'await ConnectAsync' runs.
            _current = conn;
            conn.MessageReceived += m => OnUi(() => { if (conn == _current) OnMessage(m); });
            conn.MessageSent += m => OnUi(() => { if (conn == _current) AddHistory(HistoryKind.Sent, m.Describe()); });
            conn.Disconnected += (reason, byUser) => OnUi(() => OnDisconnected(conn, reason, byUser));

            _connecting = true;
            _connectCts = new CancellationTokenSource();
            SetStatus("● Connecting…", Color.FromArgb(254, 243, 199), Color.FromArgb(146, 64, 14));
            AddHistory(HistoryKind.Info, $"Connecting to {host}:{port} as {name} ({role})…");
            UpdateControls();
            try
            {
                ClinicMessage welcome = await conn.ConnectAsync(host, port, name, role, ConnectTimeout, _connectCts.Token);
                _conn = conn;
                SetStatus($"● Connected to {host}:{port}", Theme.SuccessTint, Color.FromArgb(21, 128, 61));
                AddHistory(HistoryKind.Received, welcome.Describe());
                lblHint.Text = $"Local endpoint {conn.LocalEndpoint}";
            }
            catch (OperationCanceledException)
            {
                _current = null;
                conn.Dispose();
                SetStatus("● Disconnected", Theme.ReadOnlyBg, Theme.TextMuted);
                AddHistory(HistoryKind.Info, "Connect cancelled.");
            }
            catch (Exception ex) when (ex is SocketException || ex is TimeoutException || ex is HubRefusedException ||
                                       ex is IOException || ex is InvalidDataException || ex is ArgumentException)
            {
                _current = null;
                conn.Dispose();
                string reason = DescribeConnectError(ex, host, port);
                SetStatus("● Connection failed", Theme.DangerTint, Theme.DangerHover);
                AddHistory(HistoryKind.Error, "Connection failed: " + reason);
                MessageBox.Show("Connection failed:\n" + reason, "Connect", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                _connecting = false;
                _connectCts.Dispose();
                _connectCts = null;
                UpdateControls();
            }
        }

        private static string DescribeConnectError(Exception ex, string host, int port)
        {
            if (ex is SocketException se)
            {
                switch (se.SocketErrorCode)
                {
                    case SocketError.ConnectionRefused:
                        return $"no server is listening on {host}:{port}. Start ClinicServer, or check the port.";
                    case SocketError.HostNotFound:
                    case SocketError.NoData:
                        return $"the address \"{host}\" could not be found.";
                    case SocketError.TimedOut:
                    case SocketError.HostUnreachable:
                    case SocketError.NetworkUnreachable:
                        return $"{host} can't be reached. Check the IP address and the network.";
                    default:
                        return se.Message;
                }
            }
            if (ex is TimeoutException) return $"{host}:{port} did not answer within {ConnectTimeout.TotalSeconds:0} seconds. Check the IP address and the firewall.";
            if (ex is HubRefusedException) return "the server refused this terminal: " + ex.Message;
            return ex.Message;
        }

        private async void btnDisconnect_Click(object sender, EventArgs e)
        {
            if (_connecting)
            {
                _connectCts?.Cancel();   // abandon a connect that is still in progress
                return;
            }
            if (_conn == null)
            {
                MessageBox.Show("Not connected.", "Disconnect", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            btnDisconnect.Enabled = false;
            try
            {
                await _conn.DisconnectAsync();   // BYE, stop the receive loop, close; the Disconnected event updates the screen
            }
            catch (Exception ex)   // async void handler: report instead of crashing
            {
                AddHistory(HistoryKind.Error, "Disconnect failed: " + ex.Message);
                UpdateControls();
            }
        }

        /// <summary>The connection ended: by us, by the server (Stop / closed), or by a network failure.</summary>
        private void OnDisconnected(HubConnection conn, string reason, bool byUser)
        {
            if (conn != _current) return;   // an old or never-established connection
            _conn = null;
            _current = null;
            lstTerminals.Items.Clear();
            lblHint.Text = "";

            if (byUser)
            {
                SetStatus("● Disconnected", Theme.ReadOnlyBg, Theme.TextMuted);
                AddHistory(HistoryKind.Info, "Disconnected.");
            }
            else
            {
                bool serverClosed = reason.StartsWith("Server closed", StringComparison.Ordinal);
                SetStatus(serverClosed ? "● Server closed the connection" : "● Connection lost", Theme.DangerTint, Theme.DangerHover);
                AddHistory(HistoryKind.Error, reason + "  Press Connect to reconnect.");
            }
            UpdateControls();
        }

        private async void FrmClient_FormClosing(object sender, FormClosingEventArgs e)
        {
            _connectCts?.Cancel();
            if (_conn != null && !_closing)
            {
                // Say BYE and close the socket properly before the window goes away.
                e.Cancel = true;
                _closing = true;
                HubConnection conn = _conn;
                try
                {
                    await conn.DisconnectAsync();
                }
                catch (Exception ex)   // async void handler: the window must still close
                {
                    Debug.WriteLine("[FrmClient] disconnect on close failed: " + ex.Message);
                    conn.Dispose();
                }
                Close();
            }
        }

        // ── Incoming messages ─────────────────────────────────────────────────
        private void OnMessage(ClinicMessage m)
        {
            switch (m.Type)
            {
                case MessageTypes.CallPatient:
                    _nowCalling = m;
                    _flashTicks = 8;          // a few quick flashes so the call is noticed
                    _flashTimer.Start();
                    pnlNowCalling.Invalidate();
                    AddHistory(HistoryKind.Call, $"Now calling {m.TicketNo} {m.PatientName} → {m.DoctorName}, {m.Room}");
                    return;

                case MessageTypes.ClientList:
                    lstTerminals.BeginUpdate();
                    lstTerminals.Items.Clear();
                    foreach (TerminalInfo t in m.Terminals ?? Enumerable.Empty<TerminalInfo>())
                        lstTerminals.Items.Add(t);
                    lstTerminals.EndUpdate();
                    AddHistory(HistoryKind.Received, m.Describe());
                    return;

                case MessageTypes.QueueStatusReply:
                    ShowQueueStatus(m);
                    AddHistory(HistoryKind.Received, m.Describe());
                    return;

                case MessageTypes.Announcement:
                    AddHistory(HistoryKind.Announcement, "Announcement: " + m.Text);
                    return;

                case MessageTypes.Error:
                    AddHistory(HistoryKind.Error, m.Describe());
                    return;

                default:
                    AddHistory(HistoryKind.Received, m.Describe());
                    return;
            }
        }

        private void ShowQueueStatus(ClinicMessage m)
        {
            lblQueueStatus.Text =
                $"Waiting: {m.GetInt(QueueStatusKeys.Waiting)}    In consultation: {m.GetInt(QueueStatusKeys.InConsultation)}    " +
                $"Completed: {m.GetInt(QueueStatusKeys.Completed)}\n(today, as of {DateTime.Now:HH:mm:ss})";
        }

        // ── Actions ───────────────────────────────────────────────────────────
        private async void btnReady_Click(object sender, EventArgs e)
        {
            await RequestAsync(btnReady, new ClinicMessage(MessageTypes.ReadyForNext));
        }

        private async void btnQueueStatus_Click(object sender, EventArgs e)
        {
            await RequestAsync(btnQueueStatus, new ClinicMessage(MessageTypes.QueueStatus));
        }

        private async void btnSend_Click(object sender, EventArgs e)
        {
            string text = txtMessage.Text.Trim();
            if (text.Length == 0) { Warn("Type a message first.", txtMessage); return; }
            if (text.Length > 500) { Warn("A message can be at most 500 characters.", txtMessage); return; }
            if (await RequestAsync(btnSend, new ClinicMessage(MessageTypes.Text, text)))
                txtMessage.Clear();
        }

        /// <summary>
        /// Sends a request and waits for its reply (the reply itself is shown by OnMessage, which sees every
        /// incoming message). Returns true when the server accepted it.
        /// </summary>
        private async Task<bool> RequestAsync(Button button, ClinicMessage request)
        {
            HubConnection conn = _conn;
            if (conn == null || !conn.IsConnected)
            {
                MessageBox.Show("Not connected. Press Connect first.", "Send", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }

            button.Enabled = false;
            try
            {
                ClinicMessage reply = await conn.RequestAsync(request, ReplyTimeout);
                return reply.Type != MessageTypes.Error;
            }
            catch (TimeoutException)
            {
                AddHistory(HistoryKind.Error, $"No reply to {request.Type} within {ReplyTimeout.TotalSeconds:0} s.");
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidOperationException || ex is SocketException)
            {
                AddHistory(HistoryKind.Error, $"{request.Type} not sent: {ex.Message}");
            }
            finally
            {
                UpdateControls();
            }
            return false;
        }

        // ── Display helpers ───────────────────────────────────────────────────
        private void UpdateControls()
        {
            bool connected = _conn != null;
            bool idle = !connected && !_connecting;
            txtHost.Enabled = nudPort.Enabled = txtName.Enabled = cmbRole.Enabled = idle;
            btnConnect.Enabled = idle;
            btnDisconnect.Enabled = connected || _connecting;
            btnDisconnect.Text = _connecting ? "Cancel" : "Disconnect";
            btnReady.Enabled = connected && (cmbRole.SelectedItem as string) == TerminalRoles.Doctor;
            btnQueueStatus.Enabled = connected;
            btnSend.Enabled = connected;
            txtMessage.Enabled = connected;
        }

        private void SetStatus(string text, Color back, Color fore)
        {
            lblStatusPill.Text = text;
            lblStatusPill.BackColor = back;
            lblStatusPill.ForeColor = fore;
            lblStatusPill.Left = lblStatusPill.Parent.ClientSize.Width - lblStatusPill.Width;
        }

        private static void Warn(string text, Control focus)
        {
            MessageBox.Show(text, "Check the input", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            focus.Focus();
        }

        private enum HistoryKind { Info, Sent, Received, Call, Announcement, Error }

        private sealed class HistoryEntry
        {
            public DateTime Time;
            public HistoryKind Kind;
            public string Text;
            public override string ToString() => $"{Time:HH:mm:ss} {Kind}: {Text}";
        }

        private void AddHistory(HistoryKind kind, string text)
        {
            int visible = (lstHistory.ClientSize.Height + lstHistory.ItemHeight - 1) / Math.Max(1, lstHistory.ItemHeight);
            bool atBottom = lstHistory.Items.Count == 0 || lstHistory.TopIndex + visible >= lstHistory.Items.Count - 1;   // user hasn't scrolled up
            lstHistory.BeginUpdate();
            lstHistory.Items.Add(new HistoryEntry { Time = DateTime.Now, Kind = kind, Text = text });
            while (lstHistory.Items.Count > MaxHistory) lstHistory.Items.RemoveAt(0);
            lstHistory.EndUpdate();
            if (atBottom) lstHistory.TopIndex = lstHistory.Items.Count - 1;
        }

        private void lstHistory_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || !(lstHistory.Items[e.Index] is HistoryEntry h)) return;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using (var bg = new SolidBrush(selected ? Theme.PrimaryTint : Theme.Surface))
                e.Graphics.FillRectangle(bg, e.Bounds);

            string tag; Color color;
            switch (h.Kind)
            {
                case HistoryKind.Sent:         tag = "SENT";      color = Theme.Info; break;
                case HistoryKind.Received:     tag = "RECEIVED";  color = Theme.PrimaryHover; break;
                case HistoryKind.Call:         tag = "CALL";      color = Theme.Success; break;
                case HistoryKind.Announcement: tag = "ANNOUNCE";  color = Theme.Warning; break;
                case HistoryKind.Error:        tag = "ERROR";     color = Theme.Danger; break;
                default:                       tag = "INFO";      color = Theme.TextMuted; break;
            }
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            int x = e.Bounds.X + S(6), timeW = S(64), tagW = S(84);
            TextRenderer.DrawText(e.Graphics, h.Time.ToString("HH:mm:ss"), Theme.Small,
                new Rectangle(x, e.Bounds.Y, timeW, e.Bounds.Height), Theme.TextMuted, flags);
            TextRenderer.DrawText(e.Graphics, tag, Theme.PillFont,
                new Rectangle(x + timeW, e.Bounds.Y, tagW, e.Bounds.Height), color, flags);
            TextRenderer.DrawText(e.Graphics, h.Text, h.Kind == HistoryKind.Announcement || h.Kind == HistoryKind.Call ? Theme.GridCellBold : Theme.Small,
                new Rectangle(x + timeW + tagW, e.Bounds.Y, e.Bounds.Right - x - timeW - tagW - S(4), e.Bounds.Height),
                Theme.TextPrimary, flags | TextFormatFlags.EndEllipsis);
        }

        // ── GDI+ "Now calling" banner ─────────────────────────────────────────
        private void pnlNowCalling_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Background);
            var r = new RectangleF(0.5f, 0.5f, pnlNowCalling.ClientSize.Width - 1.5f, pnlNowCalling.ClientSize.Height - 1.5f);
            if (r.Width < 40 || r.Height < 40) return;

            bool flashOn = _flashTicks > 0 && _flashTicks % 2 == 0;
            Color from = _nowCalling == null ? Theme.SidebarHover : (flashOn ? Theme.Success : Theme.PrimaryHover);
            Color to = _nowCalling == null ? Theme.Sidebar : Theme.Primary;
            using (GraphicsPath path = Theme.RoundedRect(r, S(12)))
            using (var brush = new LinearGradientBrush(r, from, to, LinearGradientMode.Horizontal))
                g.FillPath(brush, path);

            int pad = S(24);
            var white = Color.White;
            var soft = Color.FromArgb(204, 251, 241);
            TextRenderer.DrawText(g, Theme.LetterSpaced("NOW CALLING"), Theme.Caption,
                new Point((int)r.X + pad, (int)r.Y + S(16)), soft);

            if (_nowCalling == null)
            {
                TextRenderer.DrawText(g, "Waiting for the next call…", Theme.Greeting,
                    new Rectangle((int)r.X + pad, (int)r.Y + S(40), (int)r.Width - 2 * pad, S(48)), white,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                TextRenderer.DrawText(g, "Calls from the reception desk appear here.", Theme.Body,
                    new Point((int)r.X + pad, (int)r.Y + S(96)), soft);
                return;
            }

            using (var ticketFont = new Font("Segoe UI Semibold", 40F))
            {
                string ticket = string.IsNullOrEmpty(_nowCalling.TicketNo) ? "—" : _nowCalling.TicketNo;
                Size tsz = TextRenderer.MeasureText(ticket, ticketFont);
                TextRenderer.DrawText(g, ticket, ticketFont, new Point((int)r.X + pad - S(4), (int)r.Y + S(34)), white);

                int textX = (int)r.X + pad + tsz.Width + S(12);
                int textW = (int)r.Right - textX - pad;
                TextRenderer.DrawText(g, _nowCalling.PatientName ?? "", Theme.Greeting,
                    new Rectangle(textX, (int)r.Y + S(40), textW, S(40)), white,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                string where = $"Please go to {_nowCalling.Room}  ·  {_nowCalling.DoctorName}";
                TextRenderer.DrawText(g, where, Theme.SectionTitle,
                    new Rectangle(textX, (int)r.Y + S(82), textW, S(26)), soft,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
            TextRenderer.DrawText(g, $"Called {_nowCalling.TimestampUtc.ToLocalTime():HH:mm:ss} by {_nowCalling.From}", Theme.Small,
                new Rectangle((int)r.X + pad, (int)r.Bottom - S(30), (int)r.Width - 2 * pad, S(20)), soft,
                TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        /// <summary>
        /// Gives each control field its field name as Control.Name, as the Designer does for designed forms,
        /// so accessibility and UI Automation tools can find the controls by name.
        /// </summary>
        private void NameControlsAfterFields()
        {
            foreach (var f in GetType().GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic))
                if (f.GetValue(this) is Control c && string.IsNullOrEmpty(c.Name))
                    c.Name = f.Name;
        }

        // ── Layout (code-built, styled with the main app's Theme) ─────────────
        private int S(int px) => Theme.S(this, px);

        private void BuildUi()
        {
            Padding = new Padding(S(24), S(12), S(24), S(20));

            // Header
            var header = new Panel { Dock = DockStyle.Top, Height = S(70), BackColor = Theme.Background, Width = S(1000) };
            var lblTitle = new Label { Text = "Clinic Terminal", AutoSize = true, Location = new Point(0, S(4)) };
            Theme.StyleTitle(lblTitle);
            var lblSub = new Label
            {
                Text = "Doctor room or waiting-room display  ·  live link to the Clinic Hub server",
                AutoSize = true, Location = new Point(S(2), S(42))
            };
            Theme.StyleLabelMuted(lblSub);
            lblStatusPill = new Label { Text = "● Disconnected", Anchor = AnchorStyles.Top | AnchorStyles.Right };
            header.Controls.AddRange(new Control[] { lblTitle, lblSub, lblStatusPill });
            Theme.MakePill(lblStatusPill, Theme.ReadOnlyBg, Theme.TextMuted);
            lblStatusPill.Location = new Point(header.Width - lblStatusPill.Width, S(14));
            header.Resize += (s, e) => lblStatusPill.Left = header.ClientSize.Width - lblStatusPill.Width;

            // Left column: connection, actions, terminals
            var leftCol = new TableLayoutPanel
            {
                Dock = DockStyle.Left, Width = S(340), ColumnCount = 1, RowCount = 3,
                BackColor = Theme.Background, Padding = new Padding(0, 0, S(12), 0)
            };
            leftCol.RowStyles.Add(new RowStyle(SizeType.Absolute, S(292)));
            leftCol.RowStyles.Add(new RowStyle(SizeType.Absolute, S(178)));
            leftCol.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            // Connection card
            Panel connCard = Card("Connection", out Panel conn);
            int y = S(4), w = S(276);
            txtHost = new TextBox();
            nudPort = new NumericUpDown { Minimum = 1024, Maximum = 65535, Value = ClinicProtocol.DefaultPort, BorderStyle = BorderStyle.FixedSingle };
            txtName = new TextBox { MaxLength = 60 };
            cmbRole = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            cmbRole.Items.AddRange(new object[] { TerminalRoles.Doctor, TerminalRoles.Display });
            AddField(conn, "Server address", txtHost, 0, y, w - S(108));   // address and port share a row
            y = AddField(conn, "Port", nudPort, w - S(96), y, S(96));
            y = AddField(conn, "Terminal name", txtName, 0, y, w);
            y = AddField(conn, "Role", cmbRole, 0, y, w);
            btnConnect = new Button { Text = "Connect" };
            btnDisconnect = new Button { Text = "Disconnect" };
            conn.Controls.AddRange(new Control[] { btnConnect, btnDisconnect });
            Theme.StylePrimaryButton(btnConnect);
            Theme.StyleSecondaryButton(btnDisconnect);
            btnConnect.SetBounds(S(1), y + S(4), (w - S(10)) / 2, S(36));
            btnDisconnect.SetBounds(btnConnect.Right + S(10), btnConnect.Top, (w - S(10)) / 2, S(36));
            Theme.StyleInput(txtHost, nudPort, txtName, cmbRole);
            btnConnect.Click += btnConnect_Click;
            btnDisconnect.Click += btnDisconnect_Click;
            cmbRole.SelectedIndexChanged += (s, e) => UpdateControls();

            // Actions card
            Panel actCard = Card("Actions", out Panel act);
            btnReady = new Button { Text = "Ready for Next Patient" };
            btnQueueStatus = new Button { Text = "Request Queue Status" };
            lblQueueStatus = new Label { Text = "Queue status: not requested yet", AutoSize = false };
            act.Controls.AddRange(new Control[] { btnReady, btnQueueStatus, lblQueueStatus });
            Theme.StyleFilledButton(btnReady, Theme.Success);
            Theme.StyleSecondaryButton(btnQueueStatus);
            btnReady.SetBounds(S(1), S(4), w, S(36));
            btnQueueStatus.SetBounds(S(1), btnReady.Bottom + S(8), w, S(36));
            Theme.StyleLabelMuted(lblQueueStatus);
            lblQueueStatus.SetBounds(S(1), btnQueueStatus.Bottom + S(8), w, S(40));
            btnReady.Click += btnReady_Click;
            btnQueueStatus.Click += btnQueueStatus_Click;

            // Connected terminals card
            Panel termCard = Card("Connected Terminals", out Panel term);
            lstTerminals = new ListBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, IntegralHeight = false, Font = Theme.Small, ForeColor = Theme.TextPrimary };
            lblHint = new Label { Dock = DockStyle.Bottom, Height = S(22), Text = "" };
            Theme.StyleLabelMuted(lblHint);
            term.Controls.Add(lstTerminals);
            term.Controls.Add(lblHint);

            leftCol.Controls.Add(connCard, 0, 0);
            leftCol.Controls.Add(actCard, 0, 1);
            leftCol.Controls.Add(termCard, 0, 2);
            connCard.Margin = actCard.Margin = new Padding(0, 0, 0, S(10));
            termCard.Margin = Padding.Empty;

            // Right: banner, history, message box
            pnlNowCalling = new Panel { Dock = DockStyle.Top, Height = S(170), BackColor = Theme.Background };
            Theme.EnableDoubleBuffer(pnlNowCalling);
            pnlNowCalling.Paint += pnlNowCalling_Paint;
            var gap = new Panel { Dock = DockStyle.Top, Height = S(12), BackColor = Theme.Background };

            Panel histCard = Card("Message History", out Panel hist);
            lstHistory = new ListBox
            {
                Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = S(24), IntegralHeight = false, BackColor = Theme.Surface
            };
            lstHistory.DrawItem += lstHistory_DrawItem;
            lstHistory.Resize += (s, e) => lstHistory.Invalidate();
            var sendRow = new Panel { Dock = DockStyle.Bottom, Height = S(56), BackColor = Theme.Surface, Width = S(600) };
            txtMessage = new TextBox
            {
                Location = new Point(S(9), S(18)), Width = sendRow.Width - S(140),
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
                PlaceholderText = "Message to the other terminals…", MaxLength = 500
            };
            btnSend = new Button { Text = "Send", Anchor = AnchorStyles.Top | AnchorStyles.Right };
            sendRow.Controls.AddRange(new Control[] { txtMessage, btnSend });
            Theme.StyleInput(txtMessage);
            Theme.StylePrimaryButton(btnSend);
            btnSend.SetBounds(sendRow.Width - S(112), S(12), S(110), S(36));
            btnSend.Click += btnSend_Click;
            txtMessage.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                if (btnSend.Enabled) btnSend.PerformClick();
            };
            hist.Controls.Add(lstHistory);
            hist.Controls.Add(sendRow);

            var right = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };
            right.Controls.Add(histCard);
            right.Controls.Add(gap);
            right.Controls.Add(pnlNowCalling);

            // Docking runs from the last-added control to the first: Fill first, edges after.
            Controls.Add(right);
            Controls.Add(leftCol);
            Controls.Add(header);
        }

        /// <summary>Caption above an input at (x, y); returns the y for the next row of fields.</summary>
        private int AddField(Panel parent, string caption, Control input, int x, int y, int width)
        {
            var lbl = new Label { Text = caption, AutoSize = true, Location = new Point(x, y) };
            Theme.StyleFieldLabel(lbl);
            bool boxed = input is TextBox;   // a TextBox gets a painted box 8/6 px around it
            input.Location = new Point(x + (boxed ? S(9) : S(1)), y + S(boxed ? 26 : 22));
            input.Width = boxed ? width - S(16) : width;
            parent.Controls.Add(lbl);
            parent.Controls.Add(input);
            return y + S(62);
        }

        /// <summary>White rounded card with a section title; <paramref name="body"/> is the area below it.</summary>
        private Panel Card(string title, out Panel body)
        {
            var card = new Panel { Dock = DockStyle.Fill, Padding = new Padding(S(16), S(10), S(16), S(14)) };
            Theme.MakeCard(card);
            var t = new Label { Text = title, Dock = DockStyle.Top, Height = S(32), TextAlign = ContentAlignment.MiddleLeft };
            Theme.StyleSectionTitle(t);
            body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface };
            card.Controls.Add(body);
            card.Controls.Add(t);
            return card;
        }
    }
}
