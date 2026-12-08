using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using ClinicManagementSystem.UI;

namespace ClinicServer
{
    /// <summary>
    /// Server window: start/stop the hub, see connected terminals, the event log and counters,
    /// and broadcast announcements. All network work happens in <see cref="HubServer"/> on
    /// background tasks; this form only shows what it reports, always on the UI thread.
    /// </summary>
    [DesignerCategory("")]   // built in code (no .Designer.cs), so nothing for the Visual Studio designer to open
    internal sealed class FrmServer : Form
    {
        private const int DefaultPort = ClinicShared.ClinicProtocol.DefaultPort;
        private const int MaxLogEntries = 2000;

        private readonly HubServer _server = new HubServer();

        // Monitor thread (see StartMonitorThread)
        private Thread _monitorThread;
        private CancellationTokenSource _monitorCts;

        private bool _busy;             // Start/Stop in progress
        private bool _closeAfterStop;   // the window was closed while the server was running

        // Controls
        private Label lblTitle, lblSubtitle, lblStatusPill, lblLanHint;
        private ComboBox cmbBind;
        private NumericUpDown nudPort;
        private Button btnStart, btnStop, btnBroadcast, btnSendSelected, btnClearLog;
        private Label lblKpiStatus, lblKpiClients, lblKpiTotal, lblKpiIn, lblKpiOut;
        private DataGridView dgvClients;
        private ListBox lstLog;
        private TextBox txtAnnouncement;
        private Label lblBroadcastHint;

        public FrmServer()
        {
            Text = "Clinic Hub Server";
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Background;
            Font = Theme.Body;
            AutoScaleMode = AutoScaleMode.None;   // sizes below are already DPI-scaled with Theme.S
            Size = new Size(Theme.S(this, 1240), Theme.S(this, 780));
            MinimumSize = new Size(Theme.S(this, 1000), Theme.S(this, 640));
            DoubleBuffered = true;

            Theme.BatchLayout(BuildUi, this);
            NameControlsAfterFields();

            _server.Log += (kind, text) => OnUi(() => AddLog(kind, text));
            _server.ClientsChanged += () => OnUi(() => ShowStats(_server.GetStats()));
            FormClosing += FrmServer_FormClosing;

            SetStatus("● Stopped", Theme.ReadOnlyBg, Theme.TextMuted);
            ShowStats(_server.GetStats());
            UpdateControls();
            AddLog("Ready", $"Choose an address and port, then press Start (default {DefaultPort}).");
            ActiveControl = btnStart;
        }

        // ── Thread-safe UI updates ────────────────────────────────────────────
        /// <summary>
        /// The classic WinForms rule: a control may only be touched by the thread that created it.
        /// HubServer raises its events on thread-pool threads, so InvokeRequired is true there and the
        /// work is queued to the UI thread with BeginInvoke (asynchronous: the network task never waits
        /// for the UI). On the UI thread itself InvokeRequired is false and the action runs directly.
        /// </summary>
        private void OnUi(Action action)
        {
            if (IsDisposed || Disposing || !IsHandleCreated) return;
            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke(new Action(() => { if (!IsDisposed) action(); }));
                }
                catch (InvalidOperationException ex)
                {
                    // The window handle was destroyed between the check and the call (form closing).
                    Debug.WriteLine("[FrmServer] UI update skipped: " + ex.Message);
                }
            }
            else
            {
                action();
            }
        }

        // ── Start / Stop ──────────────────────────────────────────────────────
        private void btnStart_Click(object sender, EventArgs e)
        {
            if (_server.IsRunning)
            {
                MessageBox.Show("The server is already running.", "Start", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            int port = (int)nudPort.Value;
            if (port < 1024 || port > 65535)   // NumericUpDown already limits it; checked again for safety
            {
                MessageBox.Show("Port must be between 1024 and 65535.", "Invalid Port", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            IPAddress address = cmbBind.SelectedIndex == 1 ? IPAddress.Any : IPAddress.Loopback;

            try
            {
                _server.Start(address, port);
            }
            catch (SocketException ex)
            {
                string reason = ex.SocketErrorCode == SocketError.AddressAlreadyInUse
                    ? $"Port {port} is already in use by another program (is another server already running?)."
                    : ex.SocketErrorCode == SocketError.AccessDenied
                        ? $"Windows refused access to port {port}. Try another port."
                        : $"Could not listen on {address}:{port}: {ex.Message}";
                SetStatus("● Error: could not start", Theme.DangerTint, Theme.DangerHover);
                AddLog("Error", reason);
                UpdateControls();
                MessageBox.Show(reason, "Server Not Started", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            SetStatus($"● Listening on {_server.ListeningOn}", Theme.SuccessTint, Color.FromArgb(21, 128, 61));
            StartMonitorThread();
            UpdateControls();
            txtAnnouncement.Focus();
        }

        private async void btnStop_Click(object sender, EventArgs e)
        {
            if (!_server.IsRunning)
            {
                MessageBox.Show("The server is not running.", "Stop", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            await StopServerAsync();
        }

        private async Task StopServerAsync()
        {
            if (_busy) return;
            _busy = true;
            UpdateControls();
            SetStatus("● Stopping…", Theme.ReadOnlyBg, Theme.TextMuted);
            try
            {
                await _server.StopAsync();
            }
            catch (Exception ex)   // never throws: btnStop_Click and FrmServer_FormClosing (async void) rely on it
            {
                AddLog("Error", "Stop: " + ex.Message);
            }
            finally
            {
                StopMonitorThread();
                _busy = false;
                if (!IsDisposed)
                {
                    SetStatus("● Stopped", Theme.ReadOnlyBg, Theme.TextMuted);
                    ShowStats(_server.GetStats());
                    UpdateControls();
                }
            }
        }

        /// <summary>Closing while running: stop cleanly first (no sockets or tasks left behind), then close.</summary>
        private async void FrmServer_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (_server.IsRunning || _busy)
            {
                e.Cancel = true;
                if (_closeAfterStop) return;   // already on its way
                _closeAfterStop = true;
                await StopServerAsync();
                Close();
                return;
            }
            StopMonitorThread();
        }

        // ── Monitor thread ────────────────────────────────────────────────────
        /// <summary>
        /// A deliberate example of an explicit worker Thread (rather than a Task or a Timer): it wakes once
        /// a second, takes a thread-safe snapshot of the server (counters via Interlocked, client list
        /// under the server's lock) and hands it to the UI thread through InvokeRequired/BeginInvoke.
        /// IsBackground = true means it can never keep the process alive; it also exits on its own as soon
        /// as Stop cancels its token (WaitOne returns immediately when the token is cancelled).
        /// </summary>
        private void StartMonitorThread()
        {
            StopMonitorThread();
            var cts = new CancellationTokenSource();
            _monitorCts = cts;
            _monitorThread = new Thread(() => MonitorLoop(cts))
            {
                IsBackground = true,
                Name = "Hub monitor"
            };
            _monitorThread.Start();
        }

        /// <summary>
        /// The thread owns its CancellationTokenSource and disposes it when the loop ends. If the UI thread
        /// disposed it right after Cancel(), this thread could still be about to read token.WaitHandle and
        /// would get an ObjectDisposedException, which on a raw Thread ends the whole process.
        /// </summary>
        private void MonitorLoop(CancellationTokenSource cts)
        {
            CancellationToken token = cts.Token;
            try
            {
                while (!token.IsCancellationRequested)
                {
                    ServerStats stats = _server.GetStats();
                    if (InvokeRequired)              // always true here: this is not the UI thread
                        OnUi(() => ShowStats(stats));
                    token.WaitHandle.WaitOne(TimeSpan.FromSeconds(1));   // 1 s pause that ends early on Stop
                }
            }
            finally
            {
                cts.Dispose();
            }
        }

        private void StopMonitorThread()
        {
            // Signal only; no Join() on the UI thread. The thread ends within moments by itself and
            // disposes the CancellationTokenSource (see MonitorLoop).
            CancellationTokenSource cts = _monitorCts;
            _monitorCts = null;
            _monitorThread = null;
            cts?.Cancel();
        }

        // ── Broadcast ─────────────────────────────────────────────────────────
        private async void btnBroadcast_Click(object sender, EventArgs e)
        {
            string text = txtAnnouncement.Text.Trim();
            if (!ValidateAnnouncement(text)) return;
            if (_server.GetStats().Clients.Count == 0)
            {
                MessageBox.Show("No terminals are connected, so there is no one to broadcast to.", "Broadcast",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            btnBroadcast.Enabled = false;
            try
            {
                int n = await _server.BroadcastAnnouncementAsync(text);
                lblBroadcastHint.Text = $"Sent to {n} terminal(s) at {DateTime.Now:HH:mm:ss}.";
                txtAnnouncement.Clear();
            }
            catch (Exception ex)   // async void handler: report instead of crashing
            {
                AddLog("Error", "Broadcast failed: " + ex.Message);
                lblBroadcastHint.Text = "Broadcast failed: " + ex.Message;
            }
            finally
            {
                UpdateControls();
            }
        }

        private async void btnSendSelected_Click(object sender, EventArgs e)
        {
            string text = txtAnnouncement.Text.Trim();
            if (!ValidateAnnouncement(text)) return;
            if (dgvClients.SelectedRows.Count == 0 || !(dgvClients.SelectedRows[0].Tag is int clientId))
            {
                MessageBox.Show("Select a terminal in the Connected Terminals list first.", "Send to Selected",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string name = dgvClients.SelectedRows[0].Cells[0].Value?.ToString();

            btnSendSelected.Enabled = false;
            try
            {
                bool ok = await _server.SendAnnouncementToAsync(clientId, text);
                lblBroadcastHint.Text = ok
                    ? $"Sent to {name} at {DateTime.Now:HH:mm:ss}."
                    : $"{name} is no longer connected (or has not said HELLO yet).";
                if (ok) txtAnnouncement.Clear();
            }
            catch (Exception ex)   // async void handler: report instead of crashing
            {
                AddLog("Error", "Send to selected failed: " + ex.Message);
                lblBroadcastHint.Text = "Send failed: " + ex.Message;
            }
            finally
            {
                UpdateControls();
            }
        }

        private bool ValidateAnnouncement(string text)
        {
            if (!_server.IsRunning)
            {
                MessageBox.Show("Start the server first.", "Broadcast", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }
            if (text.Length == 0)
            {
                MessageBox.Show("Type an announcement first.", "Broadcast", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtAnnouncement.Focus();
                return false;
            }
            if (text.Length > 500)
            {
                MessageBox.Show("An announcement can be at most 500 characters.", "Broadcast", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            return true;
        }

        // ── Display ───────────────────────────────────────────────────────────
        private void UpdateControls()
        {
            bool running = _server.IsRunning;
            btnStart.Enabled = !running && !_busy;
            btnStop.Enabled = running && !_busy;
            cmbBind.Enabled = !running && !_busy;
            nudPort.Enabled = !running && !_busy;
            btnBroadcast.Enabled = running && !_busy;
            btnSendSelected.Enabled = running && !_busy;
        }

        private void SetStatus(string text, Color back, Color fore)
        {
            lblStatusPill.Text = text;
            lblStatusPill.BackColor = back;
            lblStatusPill.ForeColor = fore;
            lblStatusPill.Left = lblStatusPill.Parent.ClientSize.Width - lblStatusPill.Width;
            lblKpiStatus.Text = _server.IsRunning ? "Listening" : (text.Contains("Error") ? "Error" : "Stopped");
        }

        /// <summary>Counters + the clients grid, updated in place (rows are matched by client id) so the selection stays.</summary>
        private void ShowStats(ServerStats s)
        {
            if (s.Running) lblKpiStatus.Text = $"Up {s.Uptime:hh\\:mm\\:ss}";
            lblKpiClients.Text = s.Clients.Count.ToString();
            lblKpiTotal.Text = s.TotalConnections.ToString("N0");
            lblKpiIn.Text = s.MessagesIn.ToString("N0");
            lblKpiOut.Text = s.MessagesOut.ToString("N0");

            var byId = s.Clients.ToDictionary(c => c.Id);
            for (int i = dgvClients.Rows.Count - 1; i >= 0; i--)
                if (!(dgvClients.Rows[i].Tag is int id) || !byId.ContainsKey(id))
                    dgvClients.Rows.RemoveAt(i);

            var existing = dgvClients.Rows.Cast<DataGridViewRow>().ToDictionary(r => (int)r.Tag);
            foreach (ClientRow c in s.Clients)
            {
                if (!existing.TryGetValue(c.Id, out DataGridViewRow row))
                {
                    int idx = dgvClients.Rows.Add();
                    row = dgvClients.Rows[idx];
                    row.Tag = c.Id;
                }
                SetCell(row, 0, c.Name);
                SetCell(row, 1, c.Role);
                SetCell(row, 2, c.Endpoint);
                SetCell(row, 3, c.ConnectedAt.ToString("HH:mm:ss"));
                SetCell(row, 4, c.In.ToString("N0"));
                SetCell(row, 5, c.Out.ToString("N0"));
                row.Cells[1].Style.ForeColor = RoleColor(c.Role);
            }
        }

        private static void SetCell(DataGridViewRow row, int col, string value)
        {
            if (!Equals(row.Cells[col].Value, value)) row.Cells[col].Value = value;   // no repaint when unchanged
        }

        private static Color RoleColor(string role)
        {
            switch (role)
            {
                case "Reception": return Color.FromArgb(194, 65, 12);
                case "Doctor":    return Color.FromArgb(29, 78, 216);
                case "Display":   return Theme.PrimaryHover;
                default:          return Theme.TextMuted;
            }
        }

        private sealed class LogEntry
        {
            public DateTime Time;
            public string Kind, Text;
            public override string ToString() => $"{Time:HH:mm:ss}  {Kind}  {Text}";
        }

        private void AddLog(string kind, string text)
        {
            bool atBottom = IsScrolledToEnd(lstLog);
            lstLog.BeginUpdate();
            lstLog.Items.Add(new LogEntry { Time = DateTime.Now, Kind = kind, Text = text });
            while (lstLog.Items.Count > MaxLogEntries) lstLog.Items.RemoveAt(0);
            lstLog.EndUpdate();
            if (atBottom) lstLog.TopIndex = lstLog.Items.Count - 1;   // follow new entries unless the user scrolled up
        }

        /// <summary>True when the last item is (at least partly) in view, i.e. the user hasn't scrolled up.</summary>
        private static bool IsScrolledToEnd(ListBox list)
        {
            if (list.Items.Count == 0) return true;
            int visible = (list.ClientSize.Height + list.ItemHeight - 1) / Math.Max(1, list.ItemHeight);   // partly visible rows count
            return list.TopIndex + visible >= list.Items.Count - 1;
        }

        private static Color LogColor(string kind)
        {
            switch (kind)
            {
                case "Error":               return Theme.Danger;
                case "Client Connected":
                case "Client Identified":   return Theme.Success;
                case "Client Disconnected": return Theme.Warning;
                case "Broadcast":           return Theme.Info;
                case "Message Received":
                case "Message Sent":        return Theme.TextMuted;
                default:                    return Theme.PrimaryHover;   // Server Started / Listening / Stopped / Ready
            }
        }

        private void lstLog_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || !(lstLog.Items[e.Index] is LogEntry entry)) return;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using (var bg = new SolidBrush(selected ? Theme.PrimaryTint : Theme.Surface))
                e.Graphics.FillRectangle(bg, e.Bounds);

            // Two lines per entry: time + event name, then the details at full width.
            int x = e.Bounds.X + Theme.S(this, 6);
            int line = e.Bounds.Height / 2;
            int width = e.Bounds.Right - x - Theme.S(this, 4);
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            int timeW = Theme.S(this, 64);
            TextRenderer.DrawText(e.Graphics, entry.Time.ToString("HH:mm:ss"), Theme.Small,
                new Rectangle(x, e.Bounds.Y + Theme.S(this, 2), timeW, line), Theme.TextMuted, flags);
            TextRenderer.DrawText(e.Graphics, entry.Kind, Theme.PillFont,
                new Rectangle(x + timeW, e.Bounds.Y + Theme.S(this, 2), width - timeW, line), LogColor(entry.Kind), flags);
            TextRenderer.DrawText(e.Graphics, entry.Text, Theme.Small,
                new Rectangle(x, e.Bounds.Y + line - Theme.S(this, 2), width, line), Theme.TextPrimary, flags);
            using (var pen = new Pen(Theme.Border))
                e.Graphics.DrawLine(pen, e.Bounds.X + Theme.S(this, 6), e.Bounds.Bottom - 1,
                                    e.Bounds.Right - Theme.S(this, 6), e.Bounds.Bottom - 1);
        }

        /// <summary>This PC's IPv4 addresses on active network adapters (what LAN clients type in).</summary>
        private static List<string> LocalLanAddresses()
        {
            var result = new List<string>();
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                        continue;
                    foreach (UnicastIPAddressInformation ip in ni.GetIPProperties().UnicastAddresses)
                        if (ip.Address.AddressFamily == AddressFamily.InterNetwork)
                            result.Add(ip.Address.ToString());
                }
            }
            catch (NetworkInformationException ex)
            {
                Debug.WriteLine("[FrmServer] could not list adapters: " + ex.Message);
            }
            return result.Distinct().ToList();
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

            // Header: title + subtitle on the left, status pill on the right
            var header = new Panel { Dock = DockStyle.Top, Height = S(70), BackColor = Theme.Background };
            lblTitle = new Label { Text = "Clinic Live Communication Hub", AutoSize = true, Location = new Point(0, S(4)) };
            Theme.StyleTitle(lblTitle);
            lblSubtitle = new Label
            {
                Text = "Server  ·  connects the reception desk, doctor-room terminals and the waiting-room display",
                AutoSize = true, Location = new Point(S(2), S(42))
            };
            Theme.StyleLabelMuted(lblSubtitle);
            lblStatusPill = new Label { Text = "● Stopped", Anchor = AnchorStyles.Top | AnchorStyles.Right };
            header.Controls.AddRange(new Control[] { lblTitle, lblSubtitle, lblStatusPill });
            Theme.MakePill(lblStatusPill, Theme.ReadOnlyBg, Theme.TextMuted);
            header.Width = S(1000);
            lblStatusPill.Location = new Point(header.Width - lblStatusPill.Width, S(14));
            header.Resize += (s, e) => lblStatusPill.Left = header.ClientSize.Width - lblStatusPill.Width;

            // Toolbar: bind address, port, Start, Stop, LAN hint
            var toolbar = new Panel { Dock = DockStyle.Top, Height = S(76), BackColor = Theme.Background, Width = S(1000) };
            var lblBind = new Label { Text = "Listen on", AutoSize = true, Location = new Point(0, S(4)) };
            Theme.StyleFieldLabel(lblBind);
            cmbBind = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(S(1), S(26)),
                Width = S(300)
            };
            cmbBind.Items.AddRange(new object[] { "127.0.0.1  (this PC only)", "0.0.0.0  (all network adapters / LAN)" });
            cmbBind.SelectedIndex = 0;
            var lblPort = new Label { Text = "Port", AutoSize = true, Location = new Point(S(320), S(4)) };
            Theme.StyleFieldLabel(lblPort);
            nudPort = new NumericUpDown
            {
                Minimum = 1024, Maximum = 65535, Value = DefaultPort,
                Location = new Point(S(320), S(26)), Width = S(110),
                BorderStyle = BorderStyle.FixedSingle, TextAlign = HorizontalAlignment.Center
            };
            btnStart = new Button { Text = "Start Server", Location = new Point(S(452), S(22)) };
            btnStop = new Button { Text = "Stop Server" };
            lblLanHint = new Label { AutoSize = true, Anchor = AnchorStyles.Top | AnchorStyles.Left };
            toolbar.Controls.AddRange(new Control[] { lblBind, cmbBind, lblPort, nudPort, btnStart, btnStop, lblLanHint });
            Theme.StyleInput(cmbBind, nudPort);
            Theme.StylePrimaryButton(btnStart);
            Theme.StyleDangerButton(btnStop);
            Theme.SizeButtonToText(btnStart, 130);
            Theme.SizeButtonToText(btnStop, 130);
            btnStart.Top = cmbBind.Top + (cmbBind.Height - btnStart.Height) / 2;
            btnStop.Location = new Point(btnStart.Right + S(10), btnStart.Top);
            List<string> lan = LocalLanAddresses();
            lblLanHint.Text = "Clients on this PC: 127.0.0.1\n" +
                              (lan.Count > 0 ? "From other PCs: " + lan[0] + "\n(choose 0.0.0.0 to allow the LAN)" : "No LAN adapter found");
            Theme.StyleLabelMuted(lblLanHint);
            lblLanHint.Location = new Point(btnStop.Right + S(24), S(8));
            btnStart.Click += btnStart_Click;
            btnStop.Click += btnStop_Click;

            // KPI strip
            var kpis = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 5, RowCount = 1 };
            for (int i = 0; i < 5; i++) kpis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));
            kpis.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            lblKpiStatus  = AddKpi(kpis, 0, "STATUS / UPTIME", Theme.Primary);
            lblKpiClients = AddKpi(kpis, 1, "CONNECTED TERMINALS", Theme.Success);
            lblKpiTotal   = AddKpi(kpis, 2, "TOTAL CONNECTIONS", Theme.Info);
            lblKpiIn      = AddKpi(kpis, 3, "MESSAGES IN", Theme.Warning);
            lblKpiOut     = AddKpi(kpis, 4, "MESSAGES OUT", Theme.PrimaryHover);
            Theme.StyleKpiStrip(kpis, 100);

            // Content: [clients grid / broadcast] | [log]
            var content = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Theme.Background };
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56F));
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44F));
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0, 0, S(8), 0), BackColor = Theme.Background };
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, S(150)));

            // Connected terminals
            Panel clientsCard = Card("Connected Terminals");
            clientsCard.Margin = new Padding(0, 0, 0, S(8));
            dgvClients = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false, MultiSelect = false
            };
            dgvClients.Columns.Add("colName", "Terminal");
            dgvClients.Columns.Add("colRole", "Role");
            dgvClients.Columns.Add("colEndpoint", "Endpoint (IP:port)");
            dgvClients.Columns.Add("colSince", "Connected");
            dgvClients.Columns.Add("colIn", "In");
            dgvClients.Columns.Add("colOut", "Out");
            dgvClients.Columns[0].FillWeight = 180;
            foreach (DataGridViewColumn c in dgvClients.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;
            AddToCard(clientsCard, dgvClients);
            Theme.StyleGrid(dgvClients);
            Theme.AttachGridMessage(dgvClients, "No terminals connected");
            Theme.SetGridLoading(dgvClients, false);
            Theme.UseCompactColumns(dgvClients, dgvClients.Columns[1], dgvClients.Columns[2], dgvClients.Columns[3], dgvClients.Columns[4], dgvClients.Columns[5]);

            // Broadcast
            Panel broadcastCard = Card("Broadcast Announcement");
            broadcastCard.Margin = Padding.Empty;
            var bc = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Size = new Size(S(600), S(90)) };
            txtAnnouncement = new TextBox
            {
                Location = new Point(S(9), S(8)), Width = bc.Width - S(18),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                PlaceholderText = "e.g. The clinic closes at 9 PM today.", MaxLength = 500
            };
            btnBroadcast = new Button { Text = "Broadcast to All" };
            btnSendSelected = new Button { Text = "Send to Selected" };
            lblBroadcastHint = new Label { AutoSize = true, Text = "" };
            bc.Controls.AddRange(new Control[] { txtAnnouncement, btnBroadcast, btnSendSelected, lblBroadcastHint });
            Theme.StyleInput(txtAnnouncement);
            Theme.StylePrimaryButton(btnBroadcast);
            Theme.StyleSecondaryButton(btnSendSelected);
            Theme.SizeButtonToText(btnBroadcast, 120);
            Theme.SizeButtonToText(btnSendSelected, 120);
            btnBroadcast.Location = new Point(S(1), txtAnnouncement.Bottom + S(14));
            btnSendSelected.Location = new Point(btnBroadcast.Right + S(10), btnBroadcast.Top);
            Theme.StyleLabelMuted(lblBroadcastHint);
            lblBroadcastHint.Location = new Point(btnSendSelected.Right + S(14), btnBroadcast.Top + S(9));
            txtAnnouncement.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                btnBroadcast.PerformClick();
            };
            btnBroadcast.Click += btnBroadcast_Click;
            btnSendSelected.Click += btnSendSelected_Click;
            AddToCard(broadcastCard, bc);

            left.Controls.Add(clientsCard, 0, 0);
            left.Controls.Add(broadcastCard, 0, 1);

            // Log
            Panel logCard = Card("Server Log");
            logCard.Margin = new Padding(S(8), 0, 0, 0);
            lstLog = new ListBox
            {
                Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = S(42), IntegralHeight = false, BackColor = Theme.Surface, HorizontalScrollbar = false
            };
            lstLog.DrawItem += lstLog_DrawItem;
            lstLog.Resize += (s, e) => lstLog.Invalidate();
            btnClearLog = new Button { Text = "Clear Log", Dock = DockStyle.Bottom };
            Theme.StyleSecondaryButton(btnClearLog);
            btnClearLog.Height = S(34);
            btnClearLog.Click += (s, e) => lstLog.Items.Clear();
            AddToCard(logCard, lstLog);
            logCard.Controls.Add(btnClearLog);
            btnClearLog.BringToFront();
            lstLog.BringToFront();

            content.Controls.Add(left, 0, 0);
            content.Controls.Add(logCard, 1, 0);

            // Docking runs from the last-added control to the first: add Fill first, the top edge last.
            Controls.Add(content);
            Controls.Add(kpis);
            Controls.Add(toolbar);
            Controls.Add(header);
        }

        private Label AddKpi(TableLayoutPanel strip, int col, string title, Color accent)
        {
            var card = new Panel { Dock = DockStyle.Fill, Size = new Size(S(200), S(84)) };
            var t = new Label { Text = title };
            var v = new Label { Text = "0" };
            card.Controls.Add(t);
            card.Controls.Add(v);
            strip.Controls.Add(card, col, 0);
            Theme.StyleKpiCard(card, t, v, accent);
            return v;
        }

        /// <summary>White rounded card with a section title on top.</summary>
        private Panel Card(string title)
        {
            var card = new Panel { Dock = DockStyle.Fill, Padding = new Padding(S(16), S(10), S(16), S(14)) };
            Theme.MakeCard(card);
            var t = new Label { Text = title, Dock = DockStyle.Top, Height = S(32), TextAlign = ContentAlignment.MiddleLeft };
            Theme.StyleSectionTitle(t);
            card.Controls.Add(t);
            return card;
        }

        private static void AddToCard(Panel card, Control body)
        {
            card.Controls.Add(body);
            body.BringToFront();   // the Fill body is docked after the title, so it takes the space below it
        }
    }
}
