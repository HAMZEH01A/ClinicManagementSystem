namespace ClinicManagementSystem.Forms
{
    partial class FrmWaitingQueue
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
                components.Dispose();
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            System.Windows.Forms.DataGridViewCellStyle hdrStyle = new System.Windows.Forms.DataGridViewCellStyle();
            System.Windows.Forms.DataGridViewCellStyle altStyle = new System.Windows.Forms.DataGridViewCellStyle();

            this.tlpQueueKpis       = new System.Windows.Forms.TableLayoutPanel();
            this.pnlCardWaiting     = new System.Windows.Forms.Panel();
            this.lblWaitingIcon     = new System.Windows.Forms.Label();
            this.lblWaitingTitle    = new System.Windows.Forms.Label();
            this.lblWaitingCount    = new System.Windows.Forms.Label();
            this.pnlCardInConsult   = new System.Windows.Forms.Panel();
            this.lblConsultIcon     = new System.Windows.Forms.Label();
            this.lblConsultTitle    = new System.Windows.Forms.Label();
            this.lblInConsultation  = new System.Windows.Forms.Label();
            this.pnlCardCompleted   = new System.Windows.Forms.Panel();
            this.lblCompletedIcon   = new System.Windows.Forms.Label();
            this.lblCompletedTitle  = new System.Windows.Forms.Label();
            this.lblCompletedCount  = new System.Windows.Forms.Label();

            this.pnlTop             = new System.Windows.Forms.Panel();
            this.lblPageTitle       = new System.Windows.Forms.Label();
            this.flpActions         = new System.Windows.Forms.FlowLayoutPanel();
            this.btnCheckIn         = new System.Windows.Forms.Button();
            this.btnRefreshQueue    = new System.Windows.Forms.Button();
            this.btnCallNext        = new System.Windows.Forms.Button();
            this.btnMarkInRoom      = new System.Windows.Forms.Button();
            this.btnMarkCompleted   = new System.Windows.Forms.Button();
            this.btnSendNotification = new System.Windows.Forms.Button();

            this.pnlGridHost        = new System.Windows.Forms.Panel();
            this.dgvWaitingQueue    = new System.Windows.Forms.DataGridView();
            this.colTicket          = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colPatient         = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colDoctor          = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colArrivalTime     = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colEstWait         = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colQueueStatus     = new System.Windows.Forms.DataGridViewTextBoxColumn();

            this.pnlRight           = new System.Windows.Forms.Panel();
            this.lblTicketHeader    = new System.Windows.Forms.Label();
            this.pnlTicketPreview   = new System.Windows.Forms.Panel();

            this.tlpQueueKpis.SuspendLayout();
            this.pnlCardWaiting.SuspendLayout();
            this.pnlCardInConsult.SuspendLayout();
            this.pnlCardCompleted.SuspendLayout();
            this.pnlTop.SuspendLayout();
            this.flpActions.SuspendLayout();
            this.pnlGridHost.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.dgvWaitingQueue)).BeginInit();
            this.pnlRight.SuspendLayout();
            this.SuspendLayout();

            // ── KPI cards: 3 equal columns, edges at 16px from both sides ──────
            this.tlpQueueKpis.BackColor = System.Drawing.Color.FromArgb(248, 250, 252);
            this.tlpQueueKpis.Dock = System.Windows.Forms.DockStyle.Top;
            this.tlpQueueKpis.Height = 95;
            this.tlpQueueKpis.Padding = new System.Windows.Forms.Padding(12, 10, 12, 10);
            this.tlpQueueKpis.ColumnCount = 3;
            this.tlpQueueKpis.RowCount = 1;
            this.tlpQueueKpis.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 33.33F));
            this.tlpQueueKpis.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 33.33F));
            this.tlpQueueKpis.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 33.34F));
            this.tlpQueueKpis.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tlpQueueKpis.Name = "tlpQueueKpis";

            System.Action<System.Windows.Forms.Panel, System.Windows.Forms.Label, System.Windows.Forms.Label, System.Windows.Forms.Label,
                          string, string, string, float, System.Drawing.Color, int> buildCard =
            (panel, iconLbl, titleLbl, valLbl, icon, title, val, valFontSize, color, col) =>
            {
                const System.Windows.Forms.AnchorStyles stretch =
                    System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;

                panel.BackColor = System.Drawing.Color.White;
                panel.Margin = new System.Windows.Forms.Padding(4);
                panel.Size = new System.Drawing.Size(380, 67);

                // Badge wide enough that "DONE" never wraps
                iconLbl.AutoSize = false;
                iconLbl.Font = new System.Drawing.Font("Segoe UI", 12F, System.Drawing.FontStyle.Bold);
                iconLbl.ForeColor = color;
                iconLbl.Location = new System.Drawing.Point(8, 14);
                iconLbl.Size = new System.Drawing.Size(64, 40);
                iconLbl.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
                iconLbl.Text = icon;

                titleLbl.Font = new System.Drawing.Font("Segoe UI", 8F, System.Drawing.FontStyle.Bold);
                titleLbl.ForeColor = System.Drawing.Color.Gray;
                titleLbl.Location = new System.Drawing.Point(78, 8);
                titleLbl.Size = new System.Drawing.Size(294, 18);
                titleLbl.Anchor = stretch;
                titleLbl.AutoEllipsis = true;
                titleLbl.Text = title;

                valLbl.Font = new System.Drawing.Font("Segoe UI", valFontSize, System.Drawing.FontStyle.Bold);
                valLbl.ForeColor = color;
                valLbl.Location = new System.Drawing.Point(78, 28);
                valLbl.Size = new System.Drawing.Size(294, 32);
                valLbl.Anchor = stretch;
                valLbl.AutoEllipsis = true;
                valLbl.Text = val;

                panel.Controls.AddRange(new System.Windows.Forms.Control[] { iconLbl, titleLbl, valLbl });
                panel.Dock = System.Windows.Forms.DockStyle.Fill;
                this.tlpQueueKpis.Controls.Add(panel, col, 0);
            };

            buildCard(this.pnlCardWaiting,   this.lblWaitingIcon,   this.lblWaitingTitle,   this.lblWaitingCount,
                      "WAIT", "CURRENTLY WAITING", "0 Patients", 16F, System.Drawing.Color.FromArgb(230, 126, 34), 0);
            buildCard(this.pnlCardInConsult, this.lblConsultIcon,   this.lblConsultTitle,   this.lblInConsultation,
                      "DOC",  "IN CONSULTATION",   "None",       10F, System.Drawing.Color.FromArgb(15, 118, 110), 1);
            buildCard(this.pnlCardCompleted, this.lblCompletedIcon, this.lblCompletedTitle, this.lblCompletedCount,
                      "DONE", "COMPLETED TODAY",   "0 Patients", 16F, System.Drawing.Color.FromArgb(39, 174, 96),  2);

            // ── Title + action buttons row ─────────────────────────────────────
            this.pnlTop.BackColor = System.Drawing.Color.White;
            this.pnlTop.Dock = System.Windows.Forms.DockStyle.Top;
            this.pnlTop.Height = 56;
            this.pnlTop.Controls.Add(this.flpActions);
            this.pnlTop.Controls.Add(this.lblPageTitle);

            this.lblPageTitle.AutoSize = true;
            this.lblPageTitle.Font = new System.Drawing.Font("Segoe UI", 13F, System.Drawing.FontStyle.Bold);
            this.lblPageTitle.ForeColor = System.Drawing.Color.FromArgb(30, 41, 59);
            this.lblPageTitle.Location = new System.Drawing.Point(14, 15);
            this.lblPageTitle.Text = "Live Waiting Room Queue";

            // Buttons flow left-to-right and hug the right edge (16px from the border,
            // same as the KPI cards and the ticket preview).
            this.flpActions.AutoSize = true;
            this.flpActions.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.flpActions.Dock = System.Windows.Forms.DockStyle.Right;
            this.flpActions.FlowDirection = System.Windows.Forms.FlowDirection.LeftToRight;
            this.flpActions.WrapContents = false;
            this.flpActions.Padding = new System.Windows.Forms.Padding(0, 12, 13, 0);
            this.flpActions.BackColor = System.Drawing.Color.White;
            this.flpActions.Name = "flpActions";

            System.Action<System.Windows.Forms.Button, string, System.Drawing.Color, int, int> setupBtn =
            (btn, text, color, width, tab) =>
            {
                btn.BackColor = color;
                btn.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
                btn.FlatAppearance.BorderSize = 0;
                btn.FlatAppearance.MouseOverBackColor = System.Windows.Forms.ControlPaint.Dark(color, 0.1f);
                btn.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold);
                btn.ForeColor = System.Drawing.Color.White;
                btn.Cursor = System.Windows.Forms.Cursors.Hand;
                btn.Margin = new System.Windows.Forms.Padding(3, 0, 3, 0);
                btn.Size = new System.Drawing.Size(width, 32);
                btn.TabIndex = tab;
                btn.Text = text;
                btn.UseVisualStyleBackColor = false;
                this.flpActions.Controls.Add(btn);
            };

            setupBtn(this.btnCheckIn,          "Check-In",        System.Drawing.Color.FromArgb(230, 126, 34), 100, 0);
            setupBtn(this.btnCallNext,         "Call Next",       System.Drawing.Color.FromArgb(15, 118, 110), 100, 1);
            setupBtn(this.btnMarkInRoom,       "In Consultation", System.Drawing.Color.FromArgb(37, 99, 235),  125, 2);
            setupBtn(this.btnMarkCompleted,    "Complete",        System.Drawing.Color.FromArgb(22, 163, 74),  100, 3);
            setupBtn(this.btnSendNotification, "Notify Doctor",   System.Drawing.Color.FromArgb(124, 58, 237), 115, 4);
            setupBtn(this.btnRefreshQueue,     "Refresh",         System.Drawing.Color.FromArgb(2, 132, 199),  90,  5);

            this.btnCheckIn.Click          += new System.EventHandler(this.btnCheckIn_Click);
            this.btnCallNext.Click         += new System.EventHandler(this.btnCallNext_Click);
            this.btnMarkInRoom.Click       += new System.EventHandler(this.btnMarkInRoom_Click);
            this.btnMarkCompleted.Click    += new System.EventHandler(this.btnMarkCompleted_Click);
            this.btnSendNotification.Click += new System.EventHandler(this.btnSendNotification_Click);
            this.btnRefreshQueue.Click     += new System.EventHandler(this.btnRefreshQueue_Click);

            // ── Queue grid (fills the left side; bottom edge matches the ticket preview) ──
            this.pnlGridHost.BackColor = System.Drawing.Color.FromArgb(248, 250, 252);
            this.pnlGridHost.Dock = System.Windows.Forms.DockStyle.Fill;
            this.pnlGridHost.Padding = new System.Windows.Forms.Padding(16, 12, 4, 12);
            this.pnlGridHost.Controls.Add(this.dgvWaitingQueue);
            this.pnlGridHost.Name = "pnlGridHost";

            this.dgvWaitingQueue.AllowUserToAddRows = false;
            this.dgvWaitingQueue.AllowUserToDeleteRows = false;
            this.dgvWaitingQueue.AllowUserToResizeRows = false;
            this.dgvWaitingQueue.ReadOnly = true;
            this.dgvWaitingQueue.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect;
            this.dgvWaitingQueue.MultiSelect = false;
            this.dgvWaitingQueue.AutoSizeColumnsMode = System.Windows.Forms.DataGridViewAutoSizeColumnsMode.Fill;
            this.dgvWaitingQueue.BackgroundColor = System.Drawing.Color.White;
            this.dgvWaitingQueue.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.dgvWaitingQueue.RowHeadersVisible = false;
            this.dgvWaitingQueue.Dock = System.Windows.Forms.DockStyle.Fill;

            hdrStyle.BackColor = System.Drawing.Color.FromArgb(30, 41, 59);
            hdrStyle.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold);
            hdrStyle.ForeColor = System.Drawing.Color.White;
            hdrStyle.Padding = new System.Windows.Forms.Padding(6);
            this.dgvWaitingQueue.ColumnHeadersDefaultCellStyle = hdrStyle;
            this.dgvWaitingQueue.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            this.dgvWaitingQueue.ColumnHeadersHeight = 36;
            this.dgvWaitingQueue.EnableHeadersVisualStyles = false;

            altStyle.BackColor = System.Drawing.Color.FromArgb(248, 250, 252);
            this.dgvWaitingQueue.AlternatingRowsDefaultCellStyle = altStyle;
            this.dgvWaitingQueue.RowTemplate.Height = 30;
            this.dgvWaitingQueue.SelectionChanged += new System.EventHandler(this.dgvWaitingQueue_SelectionChanged);

            this.colTicket.Name = "colTicket";           this.colTicket.HeaderText = "Ticket #";         this.colTicket.FillWeight = 65;
            this.colPatient.Name = "colPatient";         this.colPatient.HeaderText = "Patient Name";     this.colPatient.FillWeight = 150;
            this.colDoctor.Name = "colDoctor";           this.colDoctor.HeaderText = "Assigned Doctor";   this.colDoctor.FillWeight = 140;
            this.colArrivalTime.Name = "colArrivalTime"; this.colArrivalTime.HeaderText = "Arrival Time";  this.colArrivalTime.FillWeight = 80;
            this.colEstWait.Name = "colEstWait";         this.colEstWait.HeaderText = "Est. Wait";         this.colEstWait.FillWeight = 65;
            this.colQueueStatus.Name = "colQueueStatus"; this.colQueueStatus.HeaderText = "Queue Status";  this.colQueueStatus.FillWeight = 90;

            this.dgvWaitingQueue.Columns.AddRange(new System.Windows.Forms.DataGridViewColumn[] {
                this.colTicket, this.colPatient, this.colDoctor,
                this.colArrivalTime, this.colEstWait, this.colQueueStatus
            });

            // ── Right panel: ticket preview fills the full height ──────────────
            this.pnlRight.BackColor = System.Drawing.Color.FromArgb(248, 250, 252);
            this.pnlRight.Dock = System.Windows.Forms.DockStyle.Right;
            this.pnlRight.Width = 310;
            this.pnlRight.Padding = new System.Windows.Forms.Padding(8, 12, 16, 12);
            // Order matters for docking: the header (Top) is docked before the preview (Fill).
            this.pnlRight.Controls.Add(this.pnlTicketPreview);
            this.pnlRight.Controls.Add(this.lblTicketHeader);

            this.lblTicketHeader.Dock = System.Windows.Forms.DockStyle.Top;
            this.lblTicketHeader.Height = 30;
            this.lblTicketHeader.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Bold);
            this.lblTicketHeader.ForeColor = System.Drawing.Color.FromArgb(30, 41, 59);
            this.lblTicketHeader.TextAlign = System.Drawing.ContentAlignment.TopLeft;
            this.lblTicketHeader.Text = "Queue Ticket Preview";

            this.pnlTicketPreview.BackColor = System.Drawing.Color.FromArgb(248, 250, 252);
            this.pnlTicketPreview.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.pnlTicketPreview.Dock = System.Windows.Forms.DockStyle.Fill;
            this.pnlTicketPreview.Paint += new System.Windows.Forms.PaintEventHandler(this.pnlTicketPreview_Paint);
            this.pnlTicketPreview.Resize += new System.EventHandler(this.pnlTicketPreview_Resize);

            // FrmWaitingQueue
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.BackColor = System.Drawing.Color.FromArgb(248, 250, 252);
            this.ClientSize = new System.Drawing.Size(1200, 580);
            this.Controls.Add(this.pnlGridHost);
            this.Controls.Add(this.pnlRight);
            this.Controls.Add(this.pnlTop);
            this.Controls.Add(this.tlpQueueKpis);
            this.Name = "FrmWaitingQueue";
            this.Text = "Waiting Room Queue";
            this.Load += new System.EventHandler(this.FrmWaitingQueue_Load);

            this.tlpQueueKpis.ResumeLayout(false);
            this.pnlCardWaiting.ResumeLayout(false);
            this.pnlCardInConsult.ResumeLayout(false);
            this.pnlCardCompleted.ResumeLayout(false);
            this.flpActions.ResumeLayout(false);
            this.pnlTop.ResumeLayout(false);
            this.pnlTop.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.dgvWaitingQueue)).EndInit();
            this.pnlGridHost.ResumeLayout(false);
            this.pnlRight.ResumeLayout(false);
            this.ResumeLayout(false);
        }

        private System.Windows.Forms.TableLayoutPanel tlpQueueKpis;
        private System.Windows.Forms.Panel pnlCardWaiting;
        private System.Windows.Forms.Label lblWaitingIcon;
        private System.Windows.Forms.Label lblWaitingTitle;
        private System.Windows.Forms.Label lblWaitingCount;
        private System.Windows.Forms.Panel pnlCardInConsult;
        private System.Windows.Forms.Label lblConsultIcon;
        private System.Windows.Forms.Label lblConsultTitle;
        private System.Windows.Forms.Label lblInConsultation;
        private System.Windows.Forms.Panel pnlCardCompleted;
        private System.Windows.Forms.Label lblCompletedIcon;
        private System.Windows.Forms.Label lblCompletedTitle;
        private System.Windows.Forms.Label lblCompletedCount;

        private System.Windows.Forms.Panel pnlTop;
        private System.Windows.Forms.Label lblPageTitle;
        private System.Windows.Forms.FlowLayoutPanel flpActions;
        private System.Windows.Forms.Button btnCheckIn;
        private System.Windows.Forms.Button btnRefreshQueue;
        private System.Windows.Forms.Button btnCallNext;
        private System.Windows.Forms.Button btnMarkInRoom;
        private System.Windows.Forms.Button btnMarkCompleted;
        private System.Windows.Forms.Button btnSendNotification;

        private System.Windows.Forms.Panel pnlGridHost;
        private System.Windows.Forms.DataGridView dgvWaitingQueue;
        private System.Windows.Forms.DataGridViewTextBoxColumn colTicket;
        private System.Windows.Forms.DataGridViewTextBoxColumn colPatient;
        private System.Windows.Forms.DataGridViewTextBoxColumn colDoctor;
        private System.Windows.Forms.DataGridViewTextBoxColumn colArrivalTime;
        private System.Windows.Forms.DataGridViewTextBoxColumn colEstWait;
        private System.Windows.Forms.DataGridViewTextBoxColumn colQueueStatus;

        private System.Windows.Forms.Panel pnlRight;
        private System.Windows.Forms.Label lblTicketHeader;
        private System.Windows.Forms.Panel pnlTicketPreview;
    }
}
