using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using ClinicManagementSystem.DAL;
using ClinicManagementSystem.Database;
using ClinicManagementSystem.Models;
using ClinicManagementSystem.Services;

namespace ClinicManagementSystem.Forms
{
    public partial class FrmMain : Form
    {
        private Form _activeChildForm = null;
        private readonly User _currentUser;

        // Designer support only; the app always opens FrmMain with the authenticated user.
        public FrmMain() : this(null) { }

        public FrmMain(User loggedInUser)
        {
            InitializeComponent();
            _currentUser = loggedInUser;
        }

        /// <summary>Only Admins may manage doctors and view financial reports.</summary>
        private bool IsAdmin => _currentUser != null && _currentUser.IsAdmin;

        private void FrmMain_Load(object sender, EventArgs e)
        {
            if (DesignMode) return;

            ApplyUserSession();

            lblCurrentDate.Text = DateTime.Now.ToString("dddd, MMMM dd, yyyy");
            timerClock.Start();

            StartNotificationServer();
            ShowDashboardHome();
        }

        // ── Logged-in user & role-based access ───────────────────────────────
        private void ApplyUserSession()
        {
            string name = _currentUser?.Username ?? "unknown";
            string userRole = (_currentUser?.Role ?? string.Empty).Trim();

            // Explicit handling for each of the three roles: the label always shows the role read from the DB.
            string roleLabel;
            Color badgeBack, badgeFore;
            if (userRole.Equals("Doctor", StringComparison.OrdinalIgnoreCase))
            {
                roleLabel = "Doctor";
                badgeBack = Color.FromArgb(219, 234, 254); badgeFore = Color.FromArgb(29, 78, 216);   // blue
            }
            else if (userRole.Equals("Receptionist", StringComparison.OrdinalIgnoreCase))
            {
                roleLabel = "Receptionist";
                badgeBack = Color.FromArgb(255, 237, 213); badgeFore = Color.FromArgb(194, 65, 12);   // orange
            }
            else if (userRole.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            {
                roleLabel = "Admin";
                badgeBack = Color.FromArgb(204, 251, 241); badgeFore = Color.FromArgb(15, 118, 110);  // teal
            }
            else
            {
                // Unknown/missing role: show it as-is and grant no admin rights.
                roleLabel = userRole.Length > 0 ? userRole : "No role";
                badgeBack = Color.FromArgb(236, 240, 241); badgeFore = Color.FromArgb(30, 41, 59);
            }

            lblUserBadge.Text = $"Logged in as: {name} ({roleLabel})";
            lblUserBadge.BackColor = badgeBack;
            lblUserBadge.ForeColor = badgeFore;
            LayoutHeaderRight();

            // Doctors management and Reports & Statistics are Admin-only: Doctor and Receptionist
            // users simply don't see them.
            bool admin = IsAdmin;
            btnNavDoctors.Visible = admin;
            btnNavReports.Visible = admin;
            RestackSidebar();

            lblKpiTotalTitle.Text = admin ? "ACTIVE DOCTORS" : "REGISTERED PATIENTS";
            BuildQuickActions();
        }

        /// <summary>Re-lays out the sidebar top-down so hidden modules leave no gaps.</summary>
        private void RestackSidebar()
        {
            const int buttonStep = 44, sectionGap = 12, headerStep = 20;
            int y = lblNavSectionCore.Top + headerStep;

            foreach (Button b in new[] { btnNavDashboard, btnNavDoctors, btnNavPatients })
                if (b.Visible) { b.Top = y; y += buttonStep; }

            y += sectionGap;
            lblNavSectionModules.Top = y;
            y += headerStep;

            foreach (Button b in new[] { btnNavAppointments, btnNavQueue, btnNavReports })
                if (b.Visible) { b.Top = y; y += buttonStep; }
        }

        /// <summary>Sizes the user badge to its text and lines the clock/date up to its left.</summary>
        private void LayoutHeaderRight()
        {
            int right = lblUserBadge.Right;
            int width = TextRenderer.MeasureText(lblUserBadge.Text, lblUserBadge.Font).Width + 24;
            lblUserBadge.SetBounds(right - width, lblUserBadge.Top, width, lblUserBadge.Height);
            lblClock.Left = lblUserBadge.Left - 10 - lblClock.Width;
            lblCurrentDate.Left = lblClock.Left - 6 - lblCurrentDate.Width;
        }

        private bool EnsureAdmin(string module)
        {
            if (IsAdmin) return true;
            MessageBox.Show($"{module} is available to Admin accounts only.", "Access Restricted",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }

        // ── TCP live notifications ────────────────────────────────────────────
        private void StartNotificationServer()
        {
            ClinicSocketService.MessageReceived += OnSocketMessage;
            ClinicSocketService.ServerError += OnSocketError;

            if (ClinicSocketService.Start(out string error))
            {
                lblNetStatus.Text = $"● Live alerts: 127.0.0.1:{ClinicSocketService.Port}";
                lblNetStatus.ForeColor = Color.FromArgb(39, 174, 96);
            }
            else
            {
                lblNetStatus.Text = "● Live alerts offline";
                lblNetStatus.ForeColor = Color.FromArgb(192, 57, 43);
                ShowBanner("Live alerts unavailable: " + error, Color.FromArgb(192, 57, 43));
            }
        }

        private void StopNotificationServer()
        {
            ClinicSocketService.MessageReceived -= OnSocketMessage;
            ClinicSocketService.ServerError -= OnSocketError;
            ClinicSocketService.Stop();
        }

        /// <summary>Runs on a thread-pool thread: marshal to the UI thread before touching controls.</summary>
        private void OnSocketMessage(ClinicMessage msg)
        {
            RunOnUiThread(() =>
            {
                Color color = msg.Type == ClinicMessage.CallPatient
                    ? Color.FromArgb(15, 118, 110)
                    : Color.FromArgb(142, 68, 173);
                ShowBanner("►  " + msg.ToBannerText() + "   (click to dismiss)", color);
            });
        }

        private void OnSocketError(string message)
        {
            RunOnUiThread(() => System.Diagnostics.Debug.WriteLine("[ClinicSocket] " + message));
        }

        private void RunOnUiThread(Action action)
        {
            if (IsDisposed || Disposing || !IsHandleCreated) return;
            try
            {
                BeginInvoke(new MethodInvoker(() =>
                {
                    if (!IsDisposed) action();
                }));
            }
            catch (InvalidOperationException ex) { System.Diagnostics.Debug.WriteLine("[FrmMain] UI update skipped, form closing: " + ex.Message); }
        }

        private void ShowBanner(string text, Color backColor)
        {
            lblLiveBanner.Text = text;
            lblLiveBanner.BackColor = backColor;
            lblLiveBanner.Visible = true;   // docking order (sidebar, header, banner, content) is set in the designer
            timerBanner.Stop();
            timerBanner.Start();
        }

        private void timerBanner_Tick(object sender, EventArgs e)
        {
            timerBanner.Stop();
            lblLiveBanner.Visible = false;
        }

        private void lblLiveBanner_Click(object sender, EventArgs e)
        {
            timerBanner.Stop();
            lblLiveBanner.Visible = false;
        }

        private void timerClock_Tick(object sender, EventArgs e)
        {
            lblClock.Text = DateTime.Now.ToString("hh:mm:ss tt");
        }

        private void OpenChildForm(Form childForm, Button navBtn)
        {
            CloseActiveChildForm();

            pnlMainContainer.Controls.Clear();
            HighlightNavButton(navBtn);

            _activeChildForm = childForm;
            childForm.TopLevel = false;
            childForm.FormBorderStyle = FormBorderStyle.None;
            childForm.Dock = DockStyle.Fill;
            pnlMainContainer.Controls.Add(childForm);
            pnlMainContainer.Tag = childForm;
            childForm.BringToFront();
            childForm.Show();
        }

        private void ShowDashboardHome()
        {
            CloseActiveChildForm();

            pnlMainContainer.Controls.Clear();
            pnlMainContainer.Controls.Add(pnlDashboardHome);
            pnlDashboardHome.Dock = DockStyle.Fill;
            pnlDashboardHome.BringToFront();

            HighlightNavButton(btnNavDashboard);
            _ = LoadDashboardAsync();   // refresh live KPIs and today's table every time the dashboard is shown
        }

        // ── Dashboard: role-aware quick actions ──────────────────────────────
        private void BuildQuickActions()
        {
            var actions = new List<(string title, string desc, Color color, Action open)>();
            Action doctors      = () => btnNavDoctors_Click(this, EventArgs.Empty);
            Action patients     = () => btnNavPatients_Click(this, EventArgs.Empty);
            Action appointments = () => btnNavAppointments_Click(this, EventArgs.Empty);
            Action queue        = () => btnNavQueue_Click(this, EventArgs.Empty);
            Action reports      = () => btnNavReports_Click(this, EventArgs.Empty);

            Color teal = Color.FromArgb(15, 118, 110), blue = Color.FromArgb(37, 99, 235),
                  orange = Color.FromArgb(230, 126, 34), purple = Color.FromArgb(124, 58, 237);

            if (IsAdmin)
            {
                actions.Add(("Doctors", "Manage profiles, specialties, working days and fees.", teal, doctors));
                actions.Add(("Patients Registry", "Register patients and update medical notes.", blue, patients));
                actions.Add(("Appointments", "Book, reschedule and cancel appointments.", orange, appointments));
                actions.Add(("Reports & Statistics", "Revenue, workload and specialty statistics.", purple, reports));
            }
            else if (_currentUser != null && _currentUser.IsDoctor)
            {
                actions.Add(("Appointments", "Today's and upcoming appointments.", orange, appointments));
                actions.Add(("Waiting Queue", "Call the next patient and complete visits.", teal, queue));
                actions.Add(("Patients Registry", "View patients and update medical notes.", blue, patients));
            }
            else
            {
                actions.Add(("Patients Registry", "Register patients and update contact details.", blue, patients));
                actions.Add(("Book Appointment", "Schedule a new appointment with a doctor.", orange, appointments));
                actions.Add(("Waiting Queue", "Check patients in and manage today's queue.", teal, queue));
            }

            tlpQuickActions.SuspendLayout();
            tlpQuickActions.Controls.Clear();
            tlpQuickActions.ColumnStyles.Clear();
            tlpQuickActions.ColumnCount = actions.Count;
            for (int i = 0; i < actions.Count; i++)
            {
                tlpQuickActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / actions.Count));
                tlpQuickActions.Controls.Add(CreateActionCard(actions[i], i, actions.Count), i, 0);
            }
            tlpQuickActions.ResumeLayout(true);
        }

        private Control CreateActionCard((string title, string desc, Color color, Action open) a, int index, int count)
        {
            var card = new Panel
            {
                BackColor = Color.White,
                Dock = DockStyle.Fill,
                Margin = new Padding(index == 0 ? 0 : 6, 0, index == count - 1 ? 0 : 6, 0),
                Cursor = Cursors.Hand
            };
            var accent = new Panel { Dock = DockStyle.Top, Height = 4, BackColor = a.color };
            var title = new Label
            {
                Text = a.title.Replace("&", "&&"),
                Font = new Font("Segoe UI", 11.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                Dock = DockStyle.Top,
                Height = 30,
                Padding = new Padding(12, 8, 8, 0),
                AutoEllipsis = true
            };
            var desc = new Label
            {
                Text = a.desc,
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = Color.FromArgb(100, 116, 139),
                Dock = DockStyle.Fill,
                Padding = new Padding(12, 4, 8, 0),
                AutoEllipsis = true
            };
            var open = new Button
            {
                Text = "Open  >",
                Dock = DockStyle.Bottom,
                Height = 30,
                FlatStyle = FlatStyle.Flat,
                BackColor = a.color,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false
            };
            open.FlatAppearance.BorderSize = 0;

            // Docking runs last-to-first: edges (accent, title, button) first, then desc fills the rest.
            card.Controls.Add(desc);
            card.Controls.Add(open);
            card.Controls.Add(title);
            card.Controls.Add(accent);

            EventHandler click = (s, e) => a.open();
            foreach (Control c in new Control[] { card, title, desc, open })
                c.Click += click;
            return card;
        }

        // ── Dashboard: live KPIs + today's table ─────────────────────────────
        private readonly AppointmentDAL _appointmentDal = new AppointmentDAL();
        private List<Appointment> _todayAppointments = new List<Appointment>();
        private bool _dashboardLoading;
        private static readonly Font StatusFont = new Font("Segoe UI", 9F, FontStyle.Bold);
        private static readonly Font NavFontBold = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        private static readonly Font NavFontRegular = new Font("Segoe UI", 9.5F, FontStyle.Regular);

        private async Task LoadDashboardAsync()
        {
            if (_dashboardLoading || IsDisposed) return;
            _dashboardLoading = true;
            bool admin = IsAdmin;
            try
            {
                var today = await _appointmentDal.SearchAsync(date: DateTime.Today);
                int total = await Task.Run(() => admin ? new DoctorDAL().GetAll().Count : new PatientDAL().GetCount());
                if (IsDisposed) return;

                _todayAppointments = today.OrderBy(a => a.SlotTime).ToList();
                lblKpiTodayValue.Text     = _todayAppointments.Count(a => a.Status != Appointment.StatusCancelled).ToString();
                lblKpiWaitingValue.Text   = _todayAppointments.Count(a => a.Status == Appointment.StatusWaiting).ToString();
                lblKpiCompletedValue.Text = _todayAppointments.Count(a => a.Status == Appointment.StatusCompleted).ToString();
                lblKpiTotalValue.Text     = total.ToString("N0");

                dgvTodayOverview.Rows.Clear();
                foreach (Appointment a in _todayAppointments)
                {
                    int idx = dgvTodayOverview.Rows.Add(a.TimeSlot, a.PatientName, a.DoctorName, a.Status);
                    DataGridViewRow row = dgvTodayOverview.Rows[idx];
                    row.Tag = a;
                    row.Cells[3].Style.ForeColor = StatusColor(a.Status);
                    row.Cells[3].Style.Font = StatusFont;
                }
                dgvTodayOverview.ClearSelection();
                lblTodayHeader.Text = _todayAppointments.Count == 0
                    ? "Today's Appointments && Queue Status  (none scheduled today)"
                    : "Today's Appointments && Queue Status  (double-click a row to open it)";
            }
            catch (Exception ex)
            {
                if (!IsDisposed)
                    lblTodayHeader.Text = "Today's Appointments && Queue Status  (could not load: " + DatabaseHelper.FriendlyMessage(ex) + ")";
            }
            finally
            {
                _dashboardLoading = false;
            }
        }

        private static Color StatusColor(string status)
        {
            switch (status)
            {
                case Appointment.StatusWaiting:        return Color.FromArgb(230, 126, 34);
                case Appointment.StatusInConsultation: return Color.FromArgb(37, 99, 235);
                case Appointment.StatusCompleted:      return Color.FromArgb(22, 163, 74);
                case Appointment.StatusCancelled:      return Color.FromArgb(192, 57, 43);
                default:                               return Color.FromArgb(30, 41, 59);
            }
        }

        /// <summary>Rows in the live queue open the Waiting Queue; everything else opens Appointments.</summary>
        private void dgvTodayOverview_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || !(dgvTodayOverview.Rows[e.RowIndex].Tag is Appointment a)) return;
            bool inQueue = a.Status == Appointment.StatusWaiting || a.Status == Appointment.StatusInConsultation;
            if (inQueue) btnNavQueue_Click(this, EventArgs.Empty);
            else btnNavAppointments_Click(this, EventArgs.Empty);
        }

        private void HighlightNavButton(Button activeBtn)
        {
            Color normalBack = Color.FromArgb(30, 41, 59);
            Color activeBack = Color.FromArgb(15, 118, 110);

            Button[] navButtons = {
                btnNavDashboard, btnNavDoctors, btnNavPatients,
                btnNavAppointments, btnNavQueue, btnNavReports
            };

            foreach (var b in navButtons)
            {
                if (b == null) continue;
                bool active = b == activeBtn;
                b.BackColor = active ? activeBack : normalBack;
                b.Font = active ? NavFontBold : NavFontRegular;   // shared fonts: no new GDI object per click
            }
        }

        private void btnNavDashboard_Click(object sender, EventArgs e)
        {
            ShowDashboardHome();
        }

        private void btnNavDoctors_Click(object sender, EventArgs e)
        {
            if (!EnsureAdmin("Doctors management")) return;
            OpenChildForm(new FrmDoctors(), btnNavDoctors);
        }

        private void btnNavPatients_Click(object sender, EventArgs e)
        {
            OpenChildForm(new FrmPatients(_currentUser), btnNavPatients);
        }

        private void btnNavAppointments_Click(object sender, EventArgs e)
        {
            OpenChildForm(new FrmAppointments(), btnNavAppointments);
        }

        private void btnNavQueue_Click(object sender, EventArgs e)
        {
            OpenChildForm(new FrmWaitingQueue(_currentUser), btnNavQueue);
        }

        private void btnNavReports_Click(object sender, EventArgs e)
        {
            if (!EnsureAdmin("Reports & Statistics")) return;
            OpenChildForm(new FrmReports(), btnNavReports);
        }

        private void btnLogout_Click(object sender, EventArgs e)
        {
            DialogResult dr = MessageBox.Show(
                "Are you sure you want to log out?",
                "Confirm Logout",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (dr == DialogResult.Yes)
            {
                // Release the TCP port and close this window properly; the next login starts a fresh FrmMain
                // (previously the old FrmMain stayed hidden and its listener would block the new one).
                _loggingOut = true;
                FrmLogin.ClearSession();
                CloseActiveChildForm();
                StopNotificationServer();   // frees port 5050 before the next FrmMain starts listening
                FrmLogin login = new FrmLogin();
                login.Show();
                this.Close();
            }
        }

        private bool _loggingOut = false;

        private void CloseActiveChildForm()
        {
            if (_activeChildForm == null) return;
            _activeChildForm.Close();
            _activeChildForm.Dispose();
            _activeChildForm = null;
        }

        private void FrmMain_FormClosing(object sender, FormClosingEventArgs e)
        {
            timerClock.Stop();
            timerBanner.Stop();
            StopNotificationServer();   // graceful socket disposal: the port is never left locked

            CloseActiveChildForm();

            if (!_loggingOut)
                Application.Exit();
        }
    }
}
