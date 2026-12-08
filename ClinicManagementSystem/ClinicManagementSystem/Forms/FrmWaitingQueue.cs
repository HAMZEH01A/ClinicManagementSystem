using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using ClinicManagementSystem.DAL;
using ClinicManagementSystem.Database;
using ClinicManagementSystem.Models;
using ClinicManagementSystem.Services;
using ClinicManagementSystem.UI;

namespace ClinicManagementSystem.Forms
{
    public partial class FrmWaitingQueue : Form, IModuleScreen
    {
        private const int MinutesPerPatient = 15;

        private static readonly Color Teal      = Theme.PrimaryHover;   // ticket header gradient start, border, number
        private static readonly Color TealLight = Theme.Primary;        // ticket header gradient end
        private static readonly Color Slate     = Theme.TextPrimary;
        private static readonly Font  StatusFont = Theme.GridCellBold;

        private readonly AppointmentDAL _dal = new AppointmentDAL();
        private List<Appointment> _queue = new List<Appointment>();
        private Appointment _ticket;          // appointment currently rendered on the ticket preview
        private bool _binding = false;
        private bool _busy = false;

        private readonly User _currentUser;
        private Label lblHubStatus;          // result of the last live alert (sent / not sent), right of the buttons

        /// <summary>Doctors work the clinical side of the queue only (call, consult, complete).</summary>
        private bool IsDoctorView => _currentUser != null && _currentUser.IsDoctor;

        public FrmWaitingQueue() : this(null) { }

        public FrmWaitingQueue(User currentUser)
        {
            InitializeComponent();
            _currentUser = currentUser;

            if (IsDoctorView)
            {
                // Check-in and paging the doctor are front-desk tasks.
                btnCheckIn.Visible = false;
                btnSendNotification.Visible = false;
                lblPageTitle.Text = "Waiting Room Queue (Doctor View)";
            }

            // Panel.DoubleBuffered is protected; enable it so the GDI+ ticket repaints without flicker.
            typeof(Panel).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)
                         ?.SetValue(pnlTicketPreview, true);

            Theme.BatchLayout(ApplyTheme, this, pnlTop, flpActions, tlpQueueKpis, pnlGridHost, pnlRight);
        }

        // ── Look only: KPI cards, header, grid and ticket panel (no behaviour) ──
        private void ApplyTheme()
        {
            DoubleBuffered = true;
            BackColor = Theme.Background;
            Padding = new Padding(Theme.S(this, 24), Theme.S(this, 4), Theme.S(this, 24), Theme.S(this, 20));

            // Header first (title row, then the action buttons), KPI strip below it.
            pnlTop.SendToBack();   // same parent, just docked first so it sits on top
            pnlTop.BackColor = Theme.Background;
            Theme.StyleTitle(lblPageTitle);
            lblPageTitle.Location = new Point(0, Theme.S(this, 14));
            flpActions.BackColor = Theme.Background;
            flpActions.Dock = DockStyle.Bottom;
            flpActions.Padding = new Padding(0, 0, 0, Theme.S(this, 14));
            Theme.StylePrimaryButton(btnCheckIn);
            Theme.StylePrimaryButton(btnCallNext);
            Theme.StyleSecondaryButton(btnMarkInRoom);
            Theme.StyleFilledButton(btnMarkCompleted, Theme.Success);
            Theme.StyleSecondaryButton(btnSendNotification);
            Theme.StyleSecondaryButton(btnRefreshQueue);
            foreach (Button b in flpActions.Controls.OfType<Button>())
            {
                Theme.SizeButtonToText(b, 96);
                b.Margin = new Padding(0, 0, Theme.S(this, 10), 0);
            }
            // Status line for the live alerts sent to the ClinicServer hub (Call Next / notify).
            lblHubStatus = new Label
            {
                Name = "lblHubStatus",
                AutoSize = true,
                Font = Theme.Small,
                ForeColor = Theme.TextMuted,
                Margin = new Padding(Theme.S(this, 6), Theme.S(this, 9), 0, 0),
                Text = ""
            };
            flpActions.Controls.Add(lblHubStatus);
            pnlTop.Height = lblPageTitle.Bottom + Theme.S(this, 14) + btnCallNext.Height + flpActions.Padding.Vertical;

            Theme.StyleKpiStrip(tlpQueueKpis, 100);
            Theme.StyleKpiCard(pnlCardWaiting, lblWaitingTitle, lblWaitingCount, Theme.Warning, lblWaitingIcon);
            Theme.StyleKpiCard(pnlCardInConsult, lblConsultTitle, lblInConsultation, Theme.Primary, lblConsultIcon);
            Theme.StyleKpiCard(pnlCardCompleted, lblCompletedTitle, lblCompletedCount, Theme.Success, lblCompletedIcon);

            pnlGridHost.BackColor = Theme.Background;
            pnlGridHost.Padding = new Padding(0, 0, Theme.S(this, 16), 0);
            Theme.StyleGrid(dgvWaitingQueue);
            Theme.AttachGridMessage(dgvWaitingQueue, "No patients in today's queue");
            Theme.AttachStatusPills(dgvWaitingQueue, colQueueStatus.Name);
            Theme.UseCompactColumns(dgvWaitingQueue, colTicket, colArrivalTime, colEstWait, colQueueStatus);

            pnlRight.BackColor = Theme.Background;
            pnlRight.Width = Theme.S(this, 320);
            pnlRight.Padding = Padding.Empty;
            Theme.StyleSectionTitle(lblTicketHeader);
            lblTicketHeader.Height = Theme.S(this, 30);
            pnlTicketPreview.BorderStyle = BorderStyle.None;
            pnlTicketPreview.BackColor = Theme.Background;
        }

        /// <summary>The ticket is drawn relative to the panel bounds, so repaint it when the panel resizes.</summary>
        private void pnlTicketPreview_Resize(object sender, EventArgs e) => pnlTicketPreview.Invalidate();

        private async void FrmWaitingQueue_Load(object sender, EventArgs e)
        {
            if (DesignMode) return;
            await LoadQueueAsync();
        }

        // ── Load / bind ───────────────────────────────────────────────────────
        private async Task LoadQueueAsync(int? selectAppointmentId = null)
        {
            int? keepId = selectAppointmentId ?? SelectedAppointment?.AppointmentID;
            UseWaitCursor = true;
            Theme.SetGridLoading(dgvWaitingQueue, true);
            try
            {
                Task<List<Appointment>> queueTask = _dal.GetTodayQueueAsync();
                Task<int> completedTask = _dal.GetCompletedTodayCountAsync();
                await Task.WhenAll(queueTask, completedTask);
                if (IsDisposed) return;

                _queue = await queueTask;           // already complete: 'await' just unwraps the result
                BindGrid(keepId);
                UpdateSummaryCards(await completedTask);
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                MessageBox.Show("Could not load today's queue:\n" + DatabaseHelper.FriendlyMessage(ex),
                    "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (!IsDisposed)
                {
                    UseWaitCursor = false;
                    Theme.SetGridLoading(dgvWaitingQueue, false);
                }
            }
        }

        private void BindGrid(int? selectId)
        {
            _binding = true;
            try
            {
                dgvWaitingQueue.Rows.Clear();
                int waitingPos = 0;

                foreach (Appointment a in _queue)
                {
                    string estWait;
                    if (a.Status == Appointment.StatusInConsultation) estWait = "Now";
                    else if (a.Status == Appointment.StatusWaiting)
                    {
                        estWait = waitingPos == 0 ? "Next" : $"~{waitingPos * MinutesPerPatient} min";
                        waitingPos++;
                    }
                    else estWait = "Not arrived";

                    string arrival = a.CheckInTime.HasValue
                        ? a.CheckInTime.Value.ToString("hh:mm tt")
                        : "—";

                    int idx = dgvWaitingQueue.Rows.Add(
                        string.IsNullOrEmpty(a.TicketLabel) ? "—" : a.TicketLabel,
                        a.PatientName,
                        a.DoctorName,
                        arrival,
                        estWait,
                        a.Status);

                    DataGridViewRow row = dgvWaitingQueue.Rows[idx];
                    row.Tag = a;
                    row.Cells["colQueueStatus"].Style.Font = StatusFont;
                    row.Cells["colQueueStatus"].Style.ForeColor = Theme.StatusColor(a.Status);
                }

                dgvWaitingQueue.ClearSelection();
                if (selectId.HasValue)
                {
                    foreach (DataGridViewRow row in dgvWaitingQueue.Rows)
                    {
                        if (row.Tag is Appointment a && a.AppointmentID == selectId.Value)
                        {
                            row.Selected = true;
                            dgvWaitingQueue.CurrentCell = row.Cells[0];
                            break;
                        }
                    }
                }
            }
            finally
            {
                _binding = false;
            }

            Appointment sel = SelectedAppointment;
            if (sel != null) RenderTicketPreview(sel);
            else if (_ticket != null)
            {
                // keep showing the last ticket if it is still in the queue, refreshed with new data
                RenderTicketPreview(_queue.FirstOrDefault(q => q.AppointmentID == _ticket.AppointmentID) ?? _ticket);
            }
            else RenderTicketPreview(null);

            UpdateButtons();
        }

        private void UpdateSummaryCards(int completedToday)
        {
            int waiting = _queue.Count(a => a.Status == Appointment.StatusWaiting);
            List<Appointment> inConsult = _queue.Where(a => a.Status == Appointment.StatusInConsultation).ToList();

            lblWaitingCount.Text = $"{waiting} {(waiting == 1 ? "Patient" : "Patients")}";
            lblCompletedCount.Text = $"{completedToday} {(completedToday == 1 ? "Patient" : "Patients")}";
            lblInConsultation.Text =
                inConsult.Count == 0 ? "None" :
                inConsult.Count == 1 ? $"{inConsult[0].TicketLabel} {inConsult[0].PatientName}" :
                $"{inConsult.Count} Patients";
        }

        private Appointment SelectedAppointment =>
            dgvWaitingQueue.SelectedRows.Count > 0 ? dgvWaitingQueue.SelectedRows[0].Tag as Appointment : null;

        private void dgvWaitingQueue_SelectionChanged(object sender, EventArgs e)
        {
            if (_binding) return;
            Appointment a = SelectedAppointment;
            if (a != null) RenderTicketPreview(a);
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            Appointment a = SelectedAppointment;
            btnCheckIn.Enabled       = !_busy && !IsDoctorView && a?.Status == Appointment.StatusScheduled;
            btnMarkInRoom.Enabled    = !_busy && a?.Status == Appointment.StatusWaiting;
            btnMarkCompleted.Enabled = !_busy && a?.Status == Appointment.StatusInConsultation;
            btnSendNotification.Enabled = !_busy && !IsDoctorView && a != null;
            btnCallNext.Enabled      = !_busy && _queue.Any(q => q.Status == Appointment.StatusWaiting);
            btnRefreshQueue.Enabled  = !_busy;
        }

        // ── Workflow actions ──────────────────────────────────────────────────
        private async void btnRefreshQueue_Click(object sender, EventArgs e) => await LoadQueueAsync();

        // Revisit from the sidebar: same as the Refresh button.
        async void IModuleScreen.RefreshData() => await LoadQueueAsync();

        /// <summary>Scheduled -> Waiting, assigning the next sequential ticket (#01, #02, ...).</summary>
        private async void btnCheckIn_Click(object sender, EventArgs e)
        {
            Appointment a = SelectedAppointment;
            if (a == null || a.Status != Appointment.StatusScheduled)
            {
                MessageBox.Show("Select a Scheduled patient to check in.", "Check-In",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            await RunActionAsync(async () =>
            {
                string user = _currentUser?.Username ?? "Staff";
                bool ok = await _dal.CheckInAsync(a.AppointmentID, user);
                if (!ok) ShowStale();
                await LoadQueueAsync(a.AppointmentID);
            });
        }

        /// <summary>Lowest waiting ticket -> In Consultation, then announce it over TCP.</summary>
        private async void btnCallNext_Click(object sender, EventArgs e)
        {
            Appointment next = _queue
                .Where(q => q.Status == Appointment.StatusWaiting)
                .OrderBy(q => q.QueueNumber ?? int.MaxValue)
                .FirstOrDefault();

            if (next == null)
            {
                MessageBox.Show("No patients are waiting. Check in a scheduled patient first.", "Queue Empty",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            await CallPatientAsync(next);
        }

        /// <summary>Calls the selected waiting patient (out of order, e.g. for an urgent case).</summary>
        private async void btnMarkInRoom_Click(object sender, EventArgs e)
        {
            Appointment a = SelectedAppointment;
            if (a == null || a.Status != Appointment.StatusWaiting)
            {
                MessageBox.Show("Select a Waiting patient first.", "Call Patient",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            await CallPatientAsync(a);
        }

        private async Task CallPatientAsync(Appointment a)
        {
            await RunActionAsync(async () =>
            {
                string user = _currentUser?.Username ?? "Staff";
                bool ok = await _dal.ChangeStatusAsync(a.AppointmentID,
                    Appointment.StatusWaiting, Appointment.StatusInConsultation, user);
                if (!ok)
                {
                    ShowStale();
                    await LoadQueueAsync();
                    return;
                }

                await LoadQueueAsync(a.AppointmentID);

                // Live alert through the ClinicServer hub: it broadcasts CALL_PATIENT to every doctor room and
                // waiting-room display. The schema has no room column; each doctor's consulting room is
                // numbered by the doctor's ID (display-only convention). If the hub is offline the patient
                // is still called (the database change above is done); the status line says so.
                var (sent, info) = await ClinicSocketService.SendCallPatientAsync(
                    a.TicketLabel, a.PatientName, a.DoctorName, $"Room {a.DoctorID}");
                ShowHubStatus(sent
                    ? $"Live alert: {a.TicketLabel} {a.PatientName} called. {info}"
                    : $"{a.PatientName} is In Consultation. Live alert not sent: {info}", sent);
            });
        }

        private void ShowHubStatus(string text, bool ok)
        {
            if (IsDisposed) return;
            lblHubStatus.Text = $"{DateTime.Now:HH:mm}  {text}";
            lblHubStatus.ForeColor = ok ? Theme.Success : Theme.Warning;
        }

        /// <summary>In Consultation -> Completed.</summary>
        private async void btnMarkCompleted_Click(object sender, EventArgs e)
        {
            Appointment a = SelectedAppointment;
            if (a == null || a.Status != Appointment.StatusInConsultation)
            {
                MessageBox.Show("Select a patient who is In Consultation.", "Complete Visit",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            await RunActionAsync(async () =>
            {
                string user = _currentUser?.Username ?? "Staff";
                bool ok = await _dal.ChangeStatusAsync(a.AppointmentID,
                    Appointment.StatusInConsultation, Appointment.StatusCompleted, user);
                if (!ok) ShowStale();
                _ticket = null;
                await LoadQueueAsync();
            });
        }

        private async void btnSendNotification_Click(object sender, EventArgs e)
        {
            Appointment a = SelectedAppointment;
            if (a == null)
            {
                MessageBox.Show("Please select a row first.", "No Selection",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            await RunActionAsync(async () =>
            {
                // A TEXT note through the hub: forwarded to the doctor-room terminals.
                string ticket = string.IsNullOrEmpty(a.TicketLabel) ? "" : a.TicketLabel + " ";
                var (sent, info) = await ClinicSocketService.SendNoteAsync(
                    $"Reception alert for {a.DoctorName}: {ticket}{a.PatientName} is waiting.", a.DoctorName);
                if (sent)
                    MessageBox.Show("Notification sent to the doctor-room terminals over TCP.\n" + info,
                        "Notification Sent", MessageBoxButtons.OK, MessageBoxIcon.Information);
                else
                    MessageBox.Show("Notification could not be delivered:\n" + info,
                        "Network Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                ShowHubStatus(sent ? "Notification sent." : "Notification not sent: " + info, sent);
            });
        }

        /// <summary>Disables the action buttons while one operation runs, and reports any failure.</summary>
        private async Task RunActionAsync(Func<Task> action)
        {
            if (_busy) return;
            _busy = true;
            UpdateButtons();
            try
            {
                await action();
            }
            catch (Exception ex)
            {
                if (!IsDisposed)
                    MessageBox.Show("Operation failed:\n" + DatabaseHelper.FriendlyMessage(ex), "Error",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _busy = false;
                if (!IsDisposed) UpdateButtons();
            }
        }

        private static void ShowStale() =>
            MessageBox.Show("This appointment was changed by someone else. The queue has been refreshed.",
                "Queue Changed", MessageBoxButtons.OK, MessageBoxIcon.Information);

        // ── GDI+ queue ticket ─────────────────────────────────────────────────
        private void RenderTicketPreview(Appointment a)
        {
            _ticket = a;
            pnlTicketPreview.Invalidate();
        }

        private static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            float d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private void pnlTicketPreview_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

                Rectangle bounds = pnlTicketPreview.ClientRectangle;
                var card = new RectangleF(10, 10, bounds.Width - 20, bounds.Height - 20);
                if (card.Width < 60 || card.Height < 120) return;

                // Drop shadow + card body
                using (GraphicsPath shadow = RoundedRect(new RectangleF(card.X + 3, card.Y + 4, card.Width, card.Height), 14))
                using (var shadowBrush = new SolidBrush(Color.FromArgb(30, 0, 0, 0)))
                    g.FillPath(shadowBrush, shadow);

                using (GraphicsPath body = RoundedRect(card, 14))
                {
                    using (var white = new SolidBrush(Color.White))
                        g.FillPath(white, body);

                    // Gradient header, clipped to the rounded card so its top corners stay rounded
                    var header = new RectangleF(card.X, card.Y, card.Width, 52);
                    GraphicsState state = g.Save();
                    g.SetClip(body);
                    using (var grad = new LinearGradientBrush(header, Teal, TealLight, LinearGradientMode.Horizontal))
                        g.FillRectangle(grad, header);
                    g.Restore(state);

                    using (var hFont = new Font("Segoe UI", 10.5F, FontStyle.Bold))
                    using (var subFont = new Font("Segoe UI", 7.5F))
                    using (var wBrush = new SolidBrush(Color.White))
                    {
                        g.DrawString("MUST CLINIC", hFont, wBrush, new RectangleF(header.X, header.Y + 6, header.Width, 22), center);
                        g.DrawString("Doctor Appointment System", subFont, wBrush, new RectangleF(header.X, header.Y + 28, header.Width, 18), center);
                    }

                    using (var borderPen = new Pen(Teal, 2))
                        g.DrawPath(borderPen, body);
                }

                if (_ticket == null)
                {
                    using (var f = new Font("Segoe UI", 9.5F, FontStyle.Italic))
                    using (var b = new SolidBrush(Theme.TextMuted))
                        g.DrawString("Select a patient in the queue\nto preview their ticket.", f, b,
                            new RectangleF(card.X, card.Y + 60, card.Width, card.Height - 60), center);
                    return;
                }

                float y = card.Y + 62;
                DrawDashedLine(g, card, y);

                // Large ticket number
                string number = string.IsNullOrEmpty(_ticket.TicketLabel) ? "--" : _ticket.TicketLabel;
                using (var numFont = new Font("Segoe UI", 40F, FontStyle.Bold))
                using (var numBrush = new SolidBrush(string.IsNullOrEmpty(_ticket.TicketLabel) ? Color.FromArgb(203, 213, 225) : Teal))
                    g.DrawString(number, numFont, numBrush, new RectangleF(card.X, y + 4, card.Width, 72), center);

                using (var lblFont = new Font("Segoe UI", 8F, FontStyle.Bold))
                using (var grayBrush = new SolidBrush(Theme.TextMuted))
                {
                    string caption = string.IsNullOrEmpty(_ticket.TicketLabel) ? "NOT CHECKED IN" : "QUEUE TICKET";
                    g.DrawString(caption, lblFont, grayBrush, new RectangleF(card.X, y + 76, card.Width, 18), center);
                }

                y += 102;
                DrawDashedLine(g, card, y);
                y += 12;

                float x = card.X + 16;
                float w = card.Width - 32;
                y = DrawTicketRow(g, "Patient", _ticket.PatientName, x, y, w);
                y = DrawTicketRow(g, "Doctor", _ticket.DoctorName, x, y, w);
                y = DrawTicketRow(g, "Specialty", _ticket.Specialty, x, y, w);
                y = DrawTicketRow(g, "Booked slot", _ticket.TimeSlot, x, y, w);
                y = DrawTicketRow(g, "Checked in",
                    _ticket.CheckInTime?.ToString("dd MMM yyyy  hh:mm tt") ?? "—", x, y, w);

                // Status pill
                Color pill = Theme.StatusColor(_ticket.Status);
                using (var pillFont = new Font("Segoe UI", 8.5F, FontStyle.Bold))
                {
                    SizeF sz = g.MeasureString(_ticket.Status.ToUpperInvariant(), pillFont);
                    var pr = new RectangleF(card.X + (card.Width - sz.Width - 24) / 2, y + 4, sz.Width + 24, 24);
                    using (GraphicsPath pp = RoundedRect(pr, 12))
                    using (var pb = new SolidBrush(pill))
                        g.FillPath(pb, pp);
                    using (var wb = new SolidBrush(Color.White))
                        g.DrawString(_ticket.Status.ToUpperInvariant(), pillFont, wb, pr, center);
                }

                // Footer
                float footerY = card.Bottom - 40;
                DrawDashedLine(g, card, footerY);
                using (var fFont = new Font("Segoe UI", 7.5F, FontStyle.Italic))
                using (var grayBrush = new SolidBrush(Theme.TextMuted))
                    g.DrawString("Please wait for your ticket number to be called.", fFont, grayBrush,
                        new RectangleF(card.X, footerY + 2, card.Width, 34), center);
            }
            catch (Exception ex)
            {
                // A paint failure must never crash the form; show the reason inside the panel instead.
                using (var f = new Font("Segoe UI", 8F))
                    g.DrawString("Ticket preview unavailable: " + DatabaseHelper.FriendlyMessage(ex), f, Brushes.DarkRed,
                        new RectangleF(10, 10, pnlTicketPreview.Width - 20, 80));
            }
            finally
            {
                center.Dispose();
            }
        }

        private static void DrawDashedLine(Graphics g, RectangleF card, float y)
        {
            using (var dashPen = new Pen(Color.FromArgb(203, 213, 225), 1) { DashStyle = DashStyle.Dash })
                g.DrawLine(dashPen, card.X + 12, y, card.Right - 12, y);
        }

        /// <summary>Draws "label   value" and returns the y for the next row.</summary>
        private static float DrawTicketRow(Graphics g, string label, string value, float x, float y, float width)
        {
            using (var labelFont = new Font("Segoe UI", 8.5F, FontStyle.Bold))
            using (var valueFont = new Font("Segoe UI", 8.5F))
            using (var labelBrush = new SolidBrush(Theme.TextMuted))
            using (var valueBrush = new SolidBrush(Slate))
            using (var trim = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                const float labelWidth = 82;
                g.DrawString(label, labelFont, labelBrush, new RectangleF(x, y, labelWidth, 20), trim);
                g.DrawString(value ?? "", valueFont, valueBrush, new RectangleF(x + labelWidth, y, width - labelWidth, 20), trim);
            }
            return y + 24;
        }
    }
}
