namespace ClinicManagementSystem.Forms
{
    partial class FrmMain
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            this.pnlSidebar = new System.Windows.Forms.Panel();
            this.lblSidebarBrand = new System.Windows.Forms.Label();
            this.lblSidebarBrandSub = new System.Windows.Forms.Label();
            this.pnlBrandDivider = new System.Windows.Forms.Panel();
            this.lblNavSectionCore = new System.Windows.Forms.Label();
            this.btnNavDashboard = new System.Windows.Forms.Button();
            this.btnNavDoctors = new System.Windows.Forms.Button();
            this.btnNavPatients = new System.Windows.Forms.Button();
            this.lblNavSectionModules = new System.Windows.Forms.Label();
            this.btnNavAppointments = new System.Windows.Forms.Button();
            this.btnNavQueue = new System.Windows.Forms.Button();
            this.btnNavReports = new System.Windows.Forms.Button();
            this.btnLogout = new System.Windows.Forms.Button();
            this.btnHeaderLogout = new System.Windows.Forms.Button();
            this.pnlHeader = new System.Windows.Forms.Panel();
            this.lblHeaderClinic = new System.Windows.Forms.Label();
            this.lblCurrentDate = new System.Windows.Forms.Label();
            this.lblClock = new System.Windows.Forms.Label();
            this.lblUserBadge = new System.Windows.Forms.Label();
            this.pnlMainContainer = new System.Windows.Forms.Panel();
            this.pnlDashboardHome = new System.Windows.Forms.Panel();
            this.lblDashGreeting = new System.Windows.Forms.Label();
            this.lblDashSubGreeting = new System.Windows.Forms.Label();
            this.pnlDashHeader = new System.Windows.Forms.Panel();
            this.tlpDashKpis = new System.Windows.Forms.TableLayoutPanel();
            this.lblKpiTodayTitle = new System.Windows.Forms.Label();
            this.lblKpiTodayValue = new System.Windows.Forms.Label();
            this.lblKpiWaitingTitle = new System.Windows.Forms.Label();
            this.lblKpiWaitingValue = new System.Windows.Forms.Label();
            this.lblKpiCompletedTitle = new System.Windows.Forms.Label();
            this.lblKpiCompletedValue = new System.Windows.Forms.Label();
            this.lblKpiTotalTitle = new System.Windows.Forms.Label();
            this.lblKpiTotalValue = new System.Windows.Forms.Label();
            this.tlpQuickActions = new System.Windows.Forms.TableLayoutPanel();
            this.lblTodayHeader = new System.Windows.Forms.Label();
            this.dgvTodayOverview = new System.Windows.Forms.DataGridView();
            this.colTodaySlot = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colTodayPatient = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colTodayDoctor = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colTodayStatus = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.timerClock = new System.Windows.Forms.Timer(this.components);
            this.lblNetStatus = new System.Windows.Forms.Label();
            this.lblLiveBanner = new System.Windows.Forms.Label();
            this.timerBanner = new System.Windows.Forms.Timer(this.components);

            this.pnlSidebar.SuspendLayout();
            this.pnlHeader.SuspendLayout();
            this.pnlMainContainer.SuspendLayout();
            this.pnlDashboardHome.SuspendLayout();
            this.pnlDashHeader.SuspendLayout();
            this.tlpDashKpis.SuspendLayout();
            this.tlpQuickActions.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.dgvTodayOverview)).BeginInit();
            this.SuspendLayout();

            // Sidebar Panel
            this.pnlSidebar.BackColor = System.Drawing.Color.FromArgb(30, 41, 59);
            this.pnlSidebar.Dock = System.Windows.Forms.DockStyle.Left;
            this.pnlSidebar.Width = 230;
            this.pnlSidebar.Controls.AddRange(new System.Windows.Forms.Control[] {
                this.lblSidebarBrand,
                this.lblSidebarBrandSub,
                this.pnlBrandDivider,
                this.lblNavSectionCore,
                this.btnNavDashboard,
                this.btnNavDoctors,
                this.btnNavPatients,
                this.lblNavSectionModules,
                this.btnNavAppointments,
                this.btnNavQueue,
                this.btnNavReports,
                this.btnLogout
            });

            // Brand
            this.lblSidebarBrand.Font = new System.Drawing.Font("Segoe UI", 12.5F, System.Drawing.FontStyle.Bold);
            this.lblSidebarBrand.ForeColor = System.Drawing.Color.White;
            this.lblSidebarBrand.Location = new System.Drawing.Point(0, 16);
            this.lblSidebarBrand.Size = new System.Drawing.Size(230, 28);
            this.lblSidebarBrand.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.lblSidebarBrand.Text = "Doctor Appointments";

            this.lblSidebarBrandSub.Font = new System.Drawing.Font("Segoe UI", 8F);
            this.lblSidebarBrandSub.ForeColor = System.Drawing.Color.FromArgb(189, 195, 199);
            this.lblSidebarBrandSub.Location = new System.Drawing.Point(0, 44);
            this.lblSidebarBrandSub.Size = new System.Drawing.Size(230, 16);
            this.lblSidebarBrandSub.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.lblSidebarBrandSub.Text = "Clinic Management System v1.0";

            this.pnlBrandDivider.BackColor = System.Drawing.Color.FromArgb(51, 65, 85);
            this.pnlBrandDivider.Location = new System.Drawing.Point(18, 68);
            this.pnlBrandDivider.Size = new System.Drawing.Size(194, 1);

            int btnY = 82;
            int navTab = 0;

            // Section 1 Header
            this.lblNavSectionCore.Font = new System.Drawing.Font("Segoe UI", 7.5F, System.Drawing.FontStyle.Bold);
            this.lblNavSectionCore.ForeColor = System.Drawing.Color.FromArgb(149, 165, 166);
            this.lblNavSectionCore.Location = new System.Drawing.Point(18, btnY);
            this.lblNavSectionCore.Size = new System.Drawing.Size(194, 16);
            this.lblNavSectionCore.Text = "MAIN MODULES";
            btnY += 20;

            System.Action<System.Windows.Forms.Button, string, int> setupNav = (btn, text, yPos) => {
                btn.BackColor = System.Drawing.Color.FromArgb(30, 41, 59);
                btn.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
                btn.FlatAppearance.BorderSize = 0;
                btn.FlatAppearance.MouseOverBackColor = System.Drawing.Color.FromArgb(51, 65, 85);
                btn.Font = new System.Drawing.Font("Segoe UI", 9.5F);
                btn.ForeColor = System.Drawing.Color.White;
                btn.Location = new System.Drawing.Point(0, yPos);
                btn.Size = new System.Drawing.Size(230, 42);
                btn.TabIndex = navTab++;
                btn.Text = text;
                btn.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
                btn.Padding = new System.Windows.Forms.Padding(18, 0, 0, 0);
            };

            setupNav(this.btnNavDashboard, "Dashboard", btnY);
            this.btnNavDashboard.Click += new System.EventHandler(this.btnNavDashboard_Click);
            btnY += 44;

            setupNav(this.btnNavDoctors, "Doctors", btnY);
            this.btnNavDoctors.Click += new System.EventHandler(this.btnNavDoctors_Click);
            btnY += 44;

            setupNav(this.btnNavPatients, "Patients Registry", btnY);
            this.btnNavPatients.Click += new System.EventHandler(this.btnNavPatients_Click);
            btnY += 56;

            // Section 2 Header
            this.lblNavSectionModules.Font = new System.Drawing.Font("Segoe UI", 7.5F, System.Drawing.FontStyle.Bold);
            this.lblNavSectionModules.ForeColor = System.Drawing.Color.FromArgb(149, 165, 166);
            this.lblNavSectionModules.Location = new System.Drawing.Point(18, btnY);
            this.lblNavSectionModules.Size = new System.Drawing.Size(194, 16);
            this.lblNavSectionModules.Text = "CLINIC OPERATIONS";
            btnY += 20;

            setupNav(this.btnNavAppointments, "Appointments", btnY);
            this.btnNavAppointments.Click += new System.EventHandler(this.btnNavAppointments_Click);
            btnY += 44;

            setupNav(this.btnNavQueue, "Waiting Queue", btnY);
            this.btnNavQueue.Click += new System.EventHandler(this.btnNavQueue_Click);
            btnY += 44;

            setupNav(this.btnNavReports, "Reports && Statistics", btnY);
            this.btnNavReports.Click += new System.EventHandler(this.btnNavReports_Click);

            // Logout Button
            // Full-width Logout pinned to the bottom of the sidebar
            this.btnLogout.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.btnLogout.Height = 45;
            this.btnLogout.BackColor = System.Drawing.Color.FromArgb(185, 28, 28);
            this.btnLogout.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnLogout.FlatAppearance.BorderSize = 0;
            this.btnLogout.FlatAppearance.MouseOverBackColor = System.Drawing.Color.FromArgb(220, 38, 38);
            this.btnLogout.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnLogout.UseVisualStyleBackColor = false;
            this.btnLogout.Font = new System.Drawing.Font("Segoe UI", 9.5F, System.Drawing.FontStyle.Bold);
            this.btnLogout.ForeColor = System.Drawing.Color.White;
            this.btnLogout.TabIndex = navTab++;
            this.btnLogout.Text = "Logout";
            this.btnLogout.Click += new System.EventHandler(this.btnLogout_Click);

            // Header Panel
            this.pnlHeader.BackColor = System.Drawing.Color.White;
            this.pnlHeader.Dock = System.Windows.Forms.DockStyle.Top;
            this.pnlHeader.Height = 55;
            this.pnlHeader.Padding = new System.Windows.Forms.Padding(18, 0, 18, 0);
            this.pnlHeader.Controls.AddRange(new System.Windows.Forms.Control[] {
                this.lblHeaderClinic,
                this.lblCurrentDate,
                this.lblClock,
                this.lblUserBadge,
                this.btnHeaderLogout,
                this.lblNetStatus
            });

            this.lblNetStatus.AutoSize = false;
            this.lblNetStatus.Font = new System.Drawing.Font("Segoe UI", 8F);
            this.lblNetStatus.ForeColor = System.Drawing.Color.FromArgb(127, 140, 141);
            this.lblNetStatus.Location = new System.Drawing.Point(270, 20);
            this.lblNetStatus.Size = new System.Drawing.Size(170, 18);
            this.lblNetStatus.Text = "Live alerts: starting...";

            // Live notification banner (shown when a TCP CALL_PATIENT message arrives)
            this.lblLiveBanner.BackColor = System.Drawing.Color.FromArgb(15, 118, 110);
            this.lblLiveBanner.Dock = System.Windows.Forms.DockStyle.Top;
            this.lblLiveBanner.Font = new System.Drawing.Font("Segoe UI", 11F, System.Drawing.FontStyle.Bold);
            this.lblLiveBanner.ForeColor = System.Drawing.Color.White;
            this.lblLiveBanner.Height = 40;
            this.lblLiveBanner.Padding = new System.Windows.Forms.Padding(18, 0, 18, 0);
            this.lblLiveBanner.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            this.lblLiveBanner.Cursor = System.Windows.Forms.Cursors.Hand;
            this.lblLiveBanner.Visible = false;
            this.lblLiveBanner.Click += new System.EventHandler(this.lblLiveBanner_Click);

            this.timerBanner.Interval = 10000;
            this.timerBanner.Tick += new System.EventHandler(this.timerBanner_Tick);

            this.lblHeaderClinic.AutoSize = true;
            this.lblHeaderClinic.Font = new System.Drawing.Font("Segoe UI", 11.5F, System.Drawing.FontStyle.Bold);
            this.lblHeaderClinic.ForeColor = System.Drawing.Color.FromArgb(30, 41, 59);
            this.lblHeaderClinic.Location = new System.Drawing.Point(18, 16);
            this.lblHeaderClinic.Text = "Doctor Appointment System";

            this.lblClock.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.lblClock.Font = new System.Drawing.Font("Segoe UI", 9.5F, System.Drawing.FontStyle.Bold);
            this.lblClock.ForeColor = System.Drawing.Color.FromArgb(15, 118, 110);
            this.lblClock.Location = new System.Drawing.Point(620, 18);
            this.lblClock.Size = new System.Drawing.Size(95, 20);
            this.lblClock.TextAlign = System.Drawing.ContentAlignment.MiddleRight;

            this.lblCurrentDate.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.lblCurrentDate.Font = new System.Drawing.Font("Segoe UI", 8.5F);
            this.lblCurrentDate.ForeColor = System.Drawing.Color.FromArgb(127, 140, 141);
            this.lblCurrentDate.Location = new System.Drawing.Point(430, 18);
            this.lblCurrentDate.Size = new System.Drawing.Size(180, 20);
            this.lblCurrentDate.TextAlign = System.Drawing.ContentAlignment.MiddleRight;

            this.lblUserBadge.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.lblUserBadge.BackColor = System.Drawing.Color.FromArgb(236, 240, 241);
            this.lblUserBadge.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold);
            this.lblUserBadge.ForeColor = System.Drawing.Color.FromArgb(30, 41, 59);
            this.lblUserBadge.Location = new System.Drawing.Point(630, 12);
            this.lblUserBadge.Size = new System.Drawing.Size(180, 30);
            this.lblUserBadge.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;

            // Header Log Out button (always visible, top-right)
            this.btnHeaderLogout.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.btnHeaderLogout.BackColor = System.Drawing.Color.FromArgb(192, 57, 43);
            this.btnHeaderLogout.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnHeaderLogout.FlatAppearance.BorderSize = 0;
            this.btnHeaderLogout.FlatAppearance.MouseOverBackColor = System.Drawing.Color.FromArgb(169, 50, 38);
            this.btnHeaderLogout.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold);
            this.btnHeaderLogout.ForeColor = System.Drawing.Color.White;
            this.btnHeaderLogout.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnHeaderLogout.Location = new System.Drawing.Point(820, 12);
            this.btnHeaderLogout.Size = new System.Drawing.Size(90, 30);
            this.btnHeaderLogout.Name = "btnHeaderLogout";
            this.btnHeaderLogout.Text = "Logout";
            this.btnHeaderLogout.Click += new System.EventHandler(this.btnLogout_Click);

            // Main Content Container
            this.pnlMainContainer.BackColor = System.Drawing.Color.FromArgb(248, 250, 252);
            this.pnlMainContainer.Dock = System.Windows.Forms.DockStyle.Fill;
            this.pnlMainContainer.Controls.Add(this.pnlDashboardHome);

            // Dashboard Home Panel: docked top-to-bottom (header, KPI strip, quick actions, today's table)
            this.pnlDashboardHome.BackColor = System.Drawing.Color.FromArgb(248, 250, 252);
            this.pnlDashboardHome.Dock = System.Windows.Forms.DockStyle.Fill;
            this.pnlDashboardHome.Padding = new System.Windows.Forms.Padding(26, 18, 26, 20);
            // Docking runs from the last control to the first, so the Fill grid is added first.
            this.pnlDashboardHome.Controls.Add(this.dgvTodayOverview);
            this.pnlDashboardHome.Controls.Add(this.lblTodayHeader);
            this.pnlDashboardHome.Controls.Add(this.tlpQuickActions);
            this.pnlDashboardHome.Controls.Add(this.tlpDashKpis);
            this.pnlDashboardHome.Controls.Add(this.pnlDashHeader);

            // Greeting header
            this.pnlDashHeader.Dock = System.Windows.Forms.DockStyle.Top;
            this.pnlDashHeader.Height = 66;
            this.pnlDashHeader.Controls.Add(this.lblDashSubGreeting);
            this.pnlDashHeader.Controls.Add(this.lblDashGreeting);

            this.lblDashGreeting.AutoSize = true;
            this.lblDashGreeting.Font = new System.Drawing.Font("Segoe UI", 18F, System.Drawing.FontStyle.Bold);
            this.lblDashGreeting.ForeColor = System.Drawing.Color.FromArgb(30, 41, 59);
            this.lblDashGreeting.Location = new System.Drawing.Point(2, 0);
            this.lblDashGreeting.Text = "Welcome to Doctor Appointment System";

            this.lblDashSubGreeting.AutoSize = true;
            this.lblDashSubGreeting.Font = new System.Drawing.Font("Segoe UI", 10F);
            this.lblDashSubGreeting.ForeColor = System.Drawing.Color.FromArgb(127, 140, 141);
            this.lblDashSubGreeting.Location = new System.Drawing.Point(4, 38);
            this.lblDashSubGreeting.Text = "Overview of today's clinic activity and scheduled appointments.";

            // KPI strip: 4 equal columns
            this.tlpDashKpis.Dock = System.Windows.Forms.DockStyle.Top;
            this.tlpDashKpis.Height = 96;
            this.tlpDashKpis.Padding = new System.Windows.Forms.Padding(0, 4, 0, 4);
            this.tlpDashKpis.ColumnCount = 4;
            this.tlpDashKpis.RowCount = 1;
            for (int c = 0; c < 4; c++)
                this.tlpDashKpis.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 25F));
            this.tlpDashKpis.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tlpDashKpis.Name = "tlpDashKpis";

            System.Action<System.Windows.Forms.Label, System.Windows.Forms.Label, string, System.Drawing.Color, int> buildKpi =
            (titleLbl, valueLbl, title, accent, col) =>
            {
                var card = new System.Windows.Forms.Panel();
                var stripe = new System.Windows.Forms.Panel();
                card.BackColor = System.Drawing.Color.White;
                card.Margin = new System.Windows.Forms.Padding(col == 0 ? 0 : 6, 0, col == 3 ? 0 : 6, 0);
                card.Size = new System.Drawing.Size(220, 86);

                stripe.BackColor = accent;
                stripe.Dock = System.Windows.Forms.DockStyle.Left;
                stripe.Width = 5;

                titleLbl.Font = new System.Drawing.Font("Segoe UI", 8F, System.Drawing.FontStyle.Bold);
                titleLbl.ForeColor = System.Drawing.Color.Gray;
                titleLbl.Location = new System.Drawing.Point(18, 12);
                titleLbl.Size = new System.Drawing.Size(196, 18);
                titleLbl.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
                titleLbl.AutoEllipsis = true;
                titleLbl.Text = title;

                valueLbl.Font = new System.Drawing.Font("Segoe UI", 20F, System.Drawing.FontStyle.Bold);
                valueLbl.ForeColor = accent;
                valueLbl.Location = new System.Drawing.Point(16, 32);
                valueLbl.Size = new System.Drawing.Size(198, 42);
                valueLbl.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
                valueLbl.Text = "-";

                card.Controls.Add(titleLbl);
                card.Controls.Add(valueLbl);
                card.Controls.Add(stripe);
                card.Dock = System.Windows.Forms.DockStyle.Fill;
                this.tlpDashKpis.Controls.Add(card, col, 0);
            };

            buildKpi(this.lblKpiTodayTitle,     this.lblKpiTodayValue,     "TODAY'S APPOINTMENTS", System.Drawing.Color.FromArgb(15, 118, 110), 0);
            buildKpi(this.lblKpiWaitingTitle,   this.lblKpiWaitingValue,   "WAITING IN QUEUE",     System.Drawing.Color.FromArgb(230, 126, 34), 1);
            buildKpi(this.lblKpiCompletedTitle, this.lblKpiCompletedValue, "COMPLETED TODAY",      System.Drawing.Color.FromArgb(22, 163, 74),  2);
            buildKpi(this.lblKpiTotalTitle,     this.lblKpiTotalValue,     "REGISTERED PATIENTS",  System.Drawing.Color.FromArgb(37, 99, 235),  3);

            // Quick actions: columns/cards are created per role in FrmMain.BuildQuickActions()
            this.tlpQuickActions.Dock = System.Windows.Forms.DockStyle.Top;
            this.tlpQuickActions.Height = 128;
            this.tlpQuickActions.Padding = new System.Windows.Forms.Padding(0, 10, 0, 6);
            this.tlpQuickActions.RowCount = 1;
            this.tlpQuickActions.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tlpQuickActions.Name = "tlpQuickActions";

            // Today's table header
            this.lblTodayHeader.Dock = System.Windows.Forms.DockStyle.Top;
            this.lblTodayHeader.Height = 34;
            this.lblTodayHeader.Font = new System.Drawing.Font("Segoe UI", 11F, System.Drawing.FontStyle.Bold);
            this.lblTodayHeader.ForeColor = System.Drawing.Color.FromArgb(30, 41, 59);
            this.lblTodayHeader.TextAlign = System.Drawing.ContentAlignment.BottomLeft;
            this.lblTodayHeader.Padding = new System.Windows.Forms.Padding(0, 0, 0, 6);
            this.lblTodayHeader.Text = "Today's Appointments && Queue Status";

            // Today's overview grid
            this.dgvTodayOverview.AllowUserToAddRows = false;
            this.dgvTodayOverview.AllowUserToDeleteRows = false;
            this.dgvTodayOverview.AllowUserToResizeRows = false;
            this.dgvTodayOverview.ReadOnly = true;
            this.dgvTodayOverview.MultiSelect = false;
            this.dgvTodayOverview.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect;
            this.dgvTodayOverview.AutoSizeColumnsMode = System.Windows.Forms.DataGridViewAutoSizeColumnsMode.Fill;
            this.dgvTodayOverview.BackgroundColor = System.Drawing.Color.White;
            this.dgvTodayOverview.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.dgvTodayOverview.RowHeadersVisible = false;
            this.dgvTodayOverview.Dock = System.Windows.Forms.DockStyle.Fill;
            this.dgvTodayOverview.EnableHeadersVisualStyles = false;
            this.dgvTodayOverview.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            this.dgvTodayOverview.ColumnHeadersHeight = 36;
            this.dgvTodayOverview.ColumnHeadersDefaultCellStyle.BackColor = System.Drawing.Color.FromArgb(30, 41, 59);
            this.dgvTodayOverview.ColumnHeadersDefaultCellStyle.ForeColor = System.Drawing.Color.White;
            this.dgvTodayOverview.ColumnHeadersDefaultCellStyle.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold);
            this.dgvTodayOverview.AlternatingRowsDefaultCellStyle.BackColor = System.Drawing.Color.FromArgb(248, 250, 252);
            this.dgvTodayOverview.RowTemplate.Height = 30;
            this.dgvTodayOverview.Name = "dgvTodayOverview";
            this.dgvTodayOverview.CellDoubleClick += new System.Windows.Forms.DataGridViewCellEventHandler(this.dgvTodayOverview_CellDoubleClick);

            this.colTodaySlot.Name = "colTodaySlot";       this.colTodaySlot.HeaderText = "Time Slot";    this.colTodaySlot.FillWeight = 70;
            this.colTodayPatient.Name = "colTodayPatient"; this.colTodayPatient.HeaderText = "Patient Name"; this.colTodayPatient.FillWeight = 150;
            this.colTodayDoctor.Name = "colTodayDoctor";   this.colTodayDoctor.HeaderText = "Doctor";       this.colTodayDoctor.FillWeight = 150;
            this.colTodayStatus.Name = "colTodayStatus";   this.colTodayStatus.HeaderText = "Status";       this.colTodayStatus.FillWeight = 90;
            this.dgvTodayOverview.Columns.AddRange(new System.Windows.Forms.DataGridViewColumn[] {
                this.colTodaySlot, this.colTodayPatient, this.colTodayDoctor, this.colTodayStatus
            });

            // Timer
            this.timerClock.Interval = 1000;
            this.timerClock.Tick += new System.EventHandler(this.timerClock_Tick);

            // FrmMain
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(1160, 650);
            this.Controls.Add(this.pnlMainContainer);
            this.Controls.Add(this.lblLiveBanner);
            this.Controls.Add(this.pnlHeader);
            this.Controls.Add(this.pnlSidebar);
            this.MinimumSize = new System.Drawing.Size(950, 600);
            this.Name = "FrmMain";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "Doctor Appointment System";
            this.WindowState = System.Windows.Forms.FormWindowState.Maximized;
            this.Load += new System.EventHandler(this.FrmMain_Load);
            this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.FrmMain_FormClosing);

            this.pnlSidebar.ResumeLayout(false);
            this.pnlHeader.ResumeLayout(false);
            this.pnlHeader.PerformLayout();
            this.pnlMainContainer.ResumeLayout(false);
            this.pnlDashboardHome.ResumeLayout(false);
            this.pnlDashHeader.ResumeLayout(false);
            this.pnlDashHeader.PerformLayout();
            this.tlpDashKpis.ResumeLayout(false);
            this.tlpQuickActions.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.dgvTodayOverview)).EndInit();
            this.ResumeLayout(false);
        }

        private System.Windows.Forms.Panel pnlSidebar;
        private System.Windows.Forms.Label lblSidebarBrand;
        private System.Windows.Forms.Label lblSidebarBrandSub;
        private System.Windows.Forms.Panel pnlBrandDivider;
        private System.Windows.Forms.Label lblNavSectionCore;
        private System.Windows.Forms.Button btnNavDashboard;
        private System.Windows.Forms.Button btnNavDoctors;
        private System.Windows.Forms.Button btnNavPatients;
        private System.Windows.Forms.Label lblNavSectionModules;
        private System.Windows.Forms.Button btnNavAppointments;
        private System.Windows.Forms.Button btnNavQueue;
        private System.Windows.Forms.Button btnNavReports;
        private System.Windows.Forms.Button btnLogout;
        private System.Windows.Forms.Button btnHeaderLogout;
        private System.Windows.Forms.Panel pnlHeader;
        private System.Windows.Forms.Label lblHeaderClinic;
        private System.Windows.Forms.Label lblCurrentDate;
        private System.Windows.Forms.Label lblClock;
        private System.Windows.Forms.Label lblUserBadge;
        private System.Windows.Forms.Panel pnlMainContainer;
        private System.Windows.Forms.Panel pnlDashboardHome;
        private System.Windows.Forms.Label lblDashGreeting;
        private System.Windows.Forms.Label lblDashSubGreeting;
        private System.Windows.Forms.Panel pnlDashHeader;
        private System.Windows.Forms.TableLayoutPanel tlpDashKpis;
        private System.Windows.Forms.Label lblKpiTodayTitle;
        private System.Windows.Forms.Label lblKpiTodayValue;
        private System.Windows.Forms.Label lblKpiWaitingTitle;
        private System.Windows.Forms.Label lblKpiWaitingValue;
        private System.Windows.Forms.Label lblKpiCompletedTitle;
        private System.Windows.Forms.Label lblKpiCompletedValue;
        private System.Windows.Forms.Label lblKpiTotalTitle;
        private System.Windows.Forms.Label lblKpiTotalValue;
        private System.Windows.Forms.TableLayoutPanel tlpQuickActions;
        private System.Windows.Forms.Label lblTodayHeader;
        private System.Windows.Forms.DataGridView dgvTodayOverview;
        private System.Windows.Forms.DataGridViewTextBoxColumn colTodaySlot;
        private System.Windows.Forms.DataGridViewTextBoxColumn colTodayPatient;
        private System.Windows.Forms.DataGridViewTextBoxColumn colTodayDoctor;
        private System.Windows.Forms.DataGridViewTextBoxColumn colTodayStatus;
        private System.Windows.Forms.Timer timerClock;
        private System.Windows.Forms.Label lblNetStatus;
        private System.Windows.Forms.Label lblLiveBanner;
        private System.Windows.Forms.Timer timerBanner;
    }
}
