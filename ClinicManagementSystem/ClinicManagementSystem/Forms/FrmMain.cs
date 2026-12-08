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
using ClinicManagementSystem.UI;
using ClinicShared;

namespace ClinicManagementSystem.Forms
{
    public partial class FrmMain : Form
    {
        private Form _activeChildForm = null;

        // Module screens are built once per login and kept (hidden) between visits; see ShowModule.
        private readonly Dictionary<string, Form> _moduleCache = new Dictionary<string, Form>();
        private readonly User _currentUser;

        // Designer support only; the app always opens FrmMain with the authenticated user.
        public FrmMain() : this(null) { }

        public FrmMain(User loggedInUser)
        {
            InitializeComponent();
            _currentUser = loggedInUser;
            Theme.BatchLayout(ApplyTheme, this, pnlSidebar, pnlHeader, pnlMainContainer, pnlDashboardHome, tlpDashKpis, tlpQuickActions);
        }

        // No WS_EX_COMPOSITED here on purpose: measured, it made a row click ~270 ms instead of ~20 ms
        // and a window resize ~1.6 s instead of ~0.4 s (Windows repaints the whole window off-screen
        // for every child move). Screen switches use a redraw freeze instead (see OpenChildForm).

        // ── Look only: sidebar, header and dashboard styling (no behaviour) ──
        private void ApplyTheme()
        {
            DoubleBuffered = true;
            MinimumSize = new Size(1200, 720);
            BackColor = Theme.Background;
            pnlMainContainer.BackColor = Theme.Background;
            Theme.EnableDoubleBuffer(pnlMainContainer);   // content host: module screens paint off-screen first
            Theme.EnableDoubleBuffer(pnlDashboardHome);

            // Sidebar
            pnlSidebar.BackColor = Theme.Sidebar;
            pnlSidebar.Padding = new Padding(Theme.S(this, 12), 0, Theme.S(this, 12), Theme.S(this, 16));
            lblSidebarBrand.Font = new Font("Segoe UI Semibold", 13F);
            lblSidebarBrand.ForeColor = Color.White;
            lblSidebarBrandSub.Font = Theme.Small;
            lblSidebarBrandSub.ForeColor = Theme.SidebarMuted;
            pnlBrandDivider.BackColor = Theme.DividerDark;
            foreach (Label caption in new[] { lblNavSectionCore, lblNavSectionModules })
            {
                caption.Text = Theme.LetterSpaced(caption.Text);
                caption.Font = Theme.Caption;
                caption.ForeColor = Theme.TextMuted;
                caption.Left = Theme.S(this, 26);
            }
            foreach (Button b in new[] { btnNavDashboard, btnNavDoctors, btnNavPatients,
                                         btnNavAppointments, btnNavQueue, btnNavReports })
            {
                // 40px pills on RestackSidebar's 44px step leave an even 4px gap between items.
                b.SetBounds(Theme.S(this, 12), b.Top, pnlSidebar.Width - Theme.S(this, 24), 40);
                b.Padding = new Padding(Theme.S(this, 14), 0, 0, 0);
                b.FlatAppearance.BorderSize = 0;
                b.Cursor = Cursors.Hand;
                b.UseVisualStyleBackColor = false;
                Theme.RoundCorners(b, 8);
            }
            Theme.StyleOutlineButton(btnLogout, Theme.Sidebar, Color.FromArgb(252, 165, 165),
                Color.FromArgb(127, 29, 29), Theme.Danger, Color.White);
            btnLogout.Height = Theme.S(this, 40);
            Theme.RoundCorners(btnLogout, 8);

            // Header: app name, live-alerts pill, date/clock, user badge, logout
            pnlHeader.BackColor = Theme.Surface;
            pnlHeader.Paint += (s, e) =>
            {
                using (var pen = new Pen(Theme.Border))
                    e.Graphics.DrawLine(pen, 0, pnlHeader.Height - 1, pnlHeader.Width, pnlHeader.Height - 1);
            };
            int mid = pnlHeader.Height / 2;
            lblHeaderClinic.Font = Theme.HeaderTitle;
            lblHeaderClinic.ForeColor = Theme.TextPrimary;
            lblHeaderClinic.Top = mid - lblHeaderClinic.Height / 2;
            Theme.MakePill(lblNetStatus, Theme.SuccessTint, Color.FromArgb(21, 128, 61));
            lblNetStatus.Location = new Point(lblHeaderClinic.Right + Theme.S(this, 16), mid - lblNetStatus.Height / 2);
            lblCurrentDate.Font = Theme.Small;
            lblCurrentDate.ForeColor = Theme.TextMuted;
            lblClock.Font = Theme.FieldLabel;
            lblClock.ForeColor = Theme.PrimaryHover;
            lblUserBadge.Font = Theme.FieldLabel;
            lblUserBadge.Top = mid - lblUserBadge.Height / 2;
            Theme.RoundCorners(lblUserBadge, 8);
            Theme.StyleOutlineButton(btnHeaderLogout, Theme.Surface, Theme.Danger,
                Color.FromArgb(254, 202, 202), Theme.DangerTint, Theme.DangerHover);
            btnHeaderLogout.Font = Theme.ButtonSmall;
            btnHeaderLogout.Top = mid - btnHeaderLogout.Height / 2;
            Theme.RoundCorners(btnHeaderLogout, 6);
            lblLiveBanner.Font = Theme.SectionTitle;

            // Dashboard
            pnlDashboardHome.BackColor = Theme.Background;
            pnlDashboardHome.Padding = new Padding(Theme.S(this, 28), Theme.S(this, 20), Theme.S(this, 28), Theme.S(this, 24));
            lblDashGreeting.Font = Theme.Greeting;
            lblDashGreeting.ForeColor = Theme.TextPrimary;
            lblDashSubGreeting.Font = Theme.Body;
            lblDashSubGreeting.ForeColor = Theme.TextMuted;
            lblDashSubGreeting.Top = lblDashGreeting.Bottom + Theme.S(this, 2);
            pnlDashHeader.Height = lblDashSubGreeting.Bottom + Theme.S(this, 16);

            Theme.StyleKpiStrip(tlpDashKpis, 104);
            Theme.StyleKpiCard((Panel)lblKpiTodayTitle.Parent, lblKpiTodayTitle, lblKpiTodayValue, Theme.Primary, DashStripe(lblKpiTodayTitle));
            Theme.StyleKpiCard((Panel)lblKpiWaitingTitle.Parent, lblKpiWaitingTitle, lblKpiWaitingValue, Theme.Warning, DashStripe(lblKpiWaitingTitle));
            Theme.StyleKpiCard((Panel)lblKpiCompletedTitle.Parent, lblKpiCompletedTitle, lblKpiCompletedValue, Theme.Success, DashStripe(lblKpiCompletedTitle));
            Theme.StyleKpiCard((Panel)lblKpiTotalTitle.Parent, lblKpiTotalTitle, lblKpiTotalValue, Theme.Info, DashStripe(lblKpiTotalTitle));

            tlpQuickActions.BackColor = Theme.Background;
            tlpQuickActions.Height = Theme.S(this, 140);
            lblTodayHeader.Font = Theme.SectionTitle;
            lblTodayHeader.ForeColor = Theme.TextPrimary;
            lblTodayHeader.Height = Theme.S(this, 40);
            Theme.StyleGrid(dgvTodayOverview);
            Theme.AttachStatusPills(dgvTodayOverview, colTodayStatus.Name);
        }

        /// <summary>The old full-height colour stripe of a dashboard KPI card (hidden; the card draws its own accent).</summary>
        private static Control DashStripe(Label title) =>
            title.Parent.Controls.OfType<Panel>().FirstOrDefault();

        /// <summary>Only Admins may manage doctors and view financial reports.</summary>
        private bool IsAdmin => _currentUser != null && _currentUser.IsAdmin;

        private void FrmMain_Load(object sender, EventArgs e)
        {
            if (DesignMode) return;

            ApplyUserSession();

            lblCurrentDate.Text = DateTime.Now.ToString("dddd, MMMM dd, yyyy");
            timerClock.Start();

            StartHubLink();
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

        // ── Live alerts: reception client of the ClinicServer hub ──────────────
        // The main app no longer listens on a port: ClinicServer is the only TCP server. This window keeps
        // one persistent connection to it (reconnecting every 5 s while it is offline) for its lifetime.
        private bool _hubStopped;

        private void StartHubLink()
        {
            ClinicSocketService.StateChanged += OnHubState;
            ClinicSocketService.MessageReceived += OnHubMessage;
            ShowHubState(ClinicSocketService.State, "● Connecting to live alerts…");
            ClinicSocketService.Start($"Reception – {_currentUser?.Username ?? "desk"}");
        }

        /// <summary>Says BYE to the hub and stops reconnecting (logout / close).</summary>
        private async Task StopHubLinkAsync()
        {
            if (_hubStopped) return;
            _hubStopped = true;
            ClinicSocketService.StateChanged -= OnHubState;
            ClinicSocketService.MessageReceived -= OnHubMessage;
            await ClinicSocketService.StopAsync();
        }

        // Both handlers run on a thread-pool thread (the hub link's receive loop): marshal first.
        private void OnHubState(HubLinkState state, string text) =>
            UiThread.RunOnUi(this, () => ShowHubState(state, text));

        private void OnHubMessage(ClinicMessage msg) =>
            UiThread.RunOnUi(this, () => ShowHubMessage(msg));

        private void ShowHubState(HubLinkState state, string text)
        {
            lblNetStatus.Text = text;
            switch (state)
            {
                case HubLinkState.Connected:
                    lblNetStatus.BackColor = Theme.SuccessTint;
                    lblNetStatus.ForeColor = Color.FromArgb(21, 128, 61);
                    break;
                case HubLinkState.Connecting:
                    lblNetStatus.BackColor = Color.FromArgb(254, 243, 199);
                    lblNetStatus.ForeColor = Color.FromArgb(146, 64, 14);
                    break;
                default:
                    lblNetStatus.BackColor = Theme.ReadOnlyBg;
                    lblNetStatus.ForeColor = Theme.TextMuted;
                    break;
            }
        }

        private void ShowHubMessage(ClinicMessage msg)
        {
            switch (msg.Type)
            {
                case MessageTypes.ReadyForNext:
                    ShowBanner($"►  {msg.From} is ready for the next patient   (click to dismiss)", Theme.Success);
                    break;
                case MessageTypes.CallPatient:   // a call made from another reception desk
                    ShowBanner($"►  Now calling {msg.TicketNo} {msg.PatientName} to {msg.DoctorName}, {msg.Room}   (click to dismiss)", Theme.PrimaryHover);
                    break;
                case MessageTypes.Announcement:
                    ShowBanner($"►  Announcement: {msg.Text}   (click to dismiss)", Theme.Info);
                    break;
                case MessageTypes.Text:
                    ShowBanner($"►  {msg.From}: {msg.Text}   (click to dismiss)", Theme.Info);
                    break;
                // WELCOME, ACK, ERROR, CLIENT_LIST, BYE: handled by the link itself, nothing to show here.
            }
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

        /// <summary>
        /// Shows a module screen. The first visit builds it (constructor, role rules, theme, first load);
        /// later visits reuse the same instance and refresh its data, so no screen is rebuilt per click.
        /// The cache lives in this FrmMain, which is per login, and is disposed on logout/close.
        /// </summary>
        private void ShowModule(string key, Func<Form> create, Button navBtn)
        {
            if (!_moduleCache.TryGetValue(key, out Form form) || form.IsDisposed)
            {
                form = create();
                _moduleCache[key] = form;
            }
            OpenChildForm(form, navBtn);
        }

        private void OpenChildForm(Form childForm, Button navBtn)
        {
            HighlightNavButton(navBtn);
            bool firstVisit = !pnlMainContainer.Controls.Contains(childForm);

            // Freeze drawing of the content area until the new screen is built, laid out and loaded:
            // the previous screen stays on show meanwhile, then the new one appears in one paint.
            Theme.SetRedraw(pnlMainContainer, false);
            try
            {
                // Only one screen visible at a time: hide the others (cached forms and the dashboard).
                pnlMainContainer.SuspendLayout();
                foreach (Control c in pnlMainContainer.Controls)
                    if (c != childForm) c.Visible = false;
                if (firstVisit)
                {
                    childForm.TopLevel = false;
                    childForm.FormBorderStyle = FormBorderStyle.None;
                    childForm.Dock = DockStyle.Fill;
                    pnlMainContainer.Controls.Add(childForm);
                }
                _activeChildForm = childForm;
                pnlMainContainer.Tag = childForm;
                childForm.BringToFront();
                pnlMainContainer.ResumeLayout(true);

                childForm.Show();
            }
            finally { Theme.SetRedraw(pnlMainContainer, true); }

            // Cached screen: it is already drawn; reload its data right after it appears.
            if (!firstVisit && childForm is IModuleScreen screen)
                BeginInvoke(new Action(() => { if (!childForm.IsDisposed && childForm.Visible) screen.RefreshData(); }));
        }


        private void ShowDashboardHome()
        {
            // Cached module screens stay in the panel, hidden; only the dashboard is shown.
            Theme.SetRedraw(pnlMainContainer, false);
            pnlMainContainer.SuspendLayout();
            if (!pnlMainContainer.Controls.Contains(pnlDashboardHome))
                pnlMainContainer.Controls.Add(pnlDashboardHome);
            foreach (Control c in pnlMainContainer.Controls)
                if (c != pnlDashboardHome) c.Visible = false;
            _activeChildForm = null;
            pnlDashboardHome.Dock = DockStyle.Fill;
            pnlDashboardHome.Visible = true;
            pnlDashboardHome.BringToFront();
            pnlMainContainer.ResumeLayout(true);
            Theme.SetRedraw(pnlMainContainer, true);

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

            Color teal = Theme.Primary, blue = Theme.Info,
                  orange = Theme.Warning, purple = Theme.Success;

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
            // White card with a short accent bar beside the title; the "Open" button is a quiet outline in the accent colour.
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(index == 0 ? 0 : Theme.S(this, 6), 0, index == count - 1 ? 0 : Theme.S(this, 6), 0),
                Padding = new Padding(Theme.S(this, 28), Theme.S(this, 12), Theme.S(this, 16), Theme.S(this, 14)),
                Cursor = Cursors.Hand
            };
            Theme.MakeCard(card);
            card.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var path = Theme.RoundedRect(new RectangleF(Theme.S(this, 14), Theme.S(this, 16), Theme.S(this, 4), Theme.S(this, 20)), Theme.S(this, 2)))
                using (var brush = new SolidBrush(a.color))
                    e.Graphics.FillPath(brush, path);
            };
            var title = new Label
            {
                Text = a.title.Replace("&", "&&"),
                Font = Theme.SectionTitle,
                ForeColor = Theme.TextPrimary,
                Dock = DockStyle.Top,
                Height = Theme.S(this, 28),
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };
            var desc = new Label
            {
                Text = a.desc,
                Font = Theme.Small,
                ForeColor = Theme.TextMuted,
                Dock = DockStyle.Fill,
                Padding = new Padding(0, Theme.S(this, 2), 0, 0),
                AutoEllipsis = true
            };
            var open = new Button
            {
                Text = "Open  >",
                Dock = DockStyle.Bottom,
                Height = Theme.S(this, 32)
            };
            Theme.StyleOutlineButton(open, Theme.Surface, Theme.Blend(a.color, Color.Black, 0.85),
                Theme.Blend(a.color, Theme.Surface, 0.35), Theme.Blend(a.color, Theme.Surface, 0.10),
                Theme.Blend(a.color, Color.Black, 0.75));
            open.Font = Theme.ButtonSmall;
            Theme.RoundCorners(open, 6);

            // Docking runs last-to-first: edges (title, button) first, then desc fills the rest.
            card.Controls.Add(desc);
            card.Controls.Add(open);
            card.Controls.Add(title);

            EventHandler click = (s, e) => a.open();
            foreach (Control c in new Control[] { card, title, desc, open })
                c.Click += click;
            return card;
        }

        // ── Dashboard: live KPIs + today's table ─────────────────────────────
        private readonly AppointmentDAL _appointmentDal = new AppointmentDAL();
        private List<Appointment> _todayAppointments = new List<Appointment>();
        private bool _dashboardLoading;
        private static readonly Font StatusFont = Theme.GridCellBold;
        private static readonly Font NavFontBold = Theme.BodySemibold;
        private static readonly Font NavFontRegular = Theme.Body;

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

        private static Color StatusColor(string status) => Theme.StatusColor(status);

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
            Color normalBack = Theme.Sidebar;
            Color activeBack = Theme.Primary;

            Button[] navButtons = {
                btnNavDashboard, btnNavDoctors, btnNavPatients,
                btnNavAppointments, btnNavQueue, btnNavReports
            };

            foreach (var b in navButtons)
            {
                if (b == null) continue;
                bool active = b == activeBtn;
                b.BackColor = active ? activeBack : normalBack;
                b.ForeColor = active ? Color.White : Theme.SidebarText;
                b.FlatAppearance.MouseOverBackColor = active ? Theme.PrimaryHover : Theme.SidebarHover;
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
            ShowModule("Doctors", () => new FrmDoctors(), btnNavDoctors);
        }

        private void btnNavPatients_Click(object sender, EventArgs e)
        {
            ShowModule("Patients", () => new FrmPatients(_currentUser), btnNavPatients);
        }

        private void btnNavAppointments_Click(object sender, EventArgs e)
        {
            ShowModule("Appointments", () => new FrmAppointments(), btnNavAppointments);
        }

        private void btnNavQueue_Click(object sender, EventArgs e)
        {
            ShowModule("Queue", () => new FrmWaitingQueue(_currentUser), btnNavQueue);
        }

        private void btnNavReports_Click(object sender, EventArgs e)
        {
            if (!EnsureAdmin("Reports & Statistics")) return;
            ShowModule("Reports", () => new FrmReports(), btnNavReports);
        }

        private async void btnLogout_Click(object sender, EventArgs e)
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
                btnLogout.Enabled = btnHeaderLogout.Enabled = false;
                FrmLogin.ClearSession();
                CloseActiveChildForm();
                try
                {
                    await StopHubLinkAsync();   // BYE to the hub, so the next login's link starts fresh
                }
                catch (Exception ex)   // async void handler: never let an error escape; logout continues regardless
                {
                    System.Diagnostics.Debug.WriteLine("[FrmMain] hub link not stopped cleanly: " + ex.Message);
                }
                FrmLogin login = new FrmLogin();
                login.Show();
                this.Close();
            }
        }

        private bool _loggingOut = false;

        /// <summary>Logout / close: dispose every cached module screen so the next login builds fresh ones.</summary>
        private void CloseActiveChildForm()
        {
            foreach (Form f in _moduleCache.Values)
            {
                if (f.IsDisposed) continue;
                f.Close();
                f.Dispose();
            }
            _moduleCache.Clear();
            _activeChildForm = null;
        }

        private async void FrmMain_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (!_hubStopped)
            {
                // Disconnect from the hub cleanly (BYE) before the window goes; then close for real.
                e.Cancel = true;
                try
                {
                    await StopHubLinkAsync();
                }
                catch (Exception ex)   // async void handler: the window must still close
                {
                    System.Diagnostics.Debug.WriteLine("[FrmMain] hub link not stopped cleanly: " + ex.Message);
                }
                Close();
                return;
            }
            timerClock.Stop();
            timerBanner.Stop();

            CloseActiveChildForm();

            if (!_loggingOut)
                Application.Exit();
        }
    }
}
