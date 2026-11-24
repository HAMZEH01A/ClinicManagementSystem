namespace ClinicManagementSystem.Forms
{
    partial class FrmReports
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

            this.pnlTop             = new System.Windows.Forms.Panel();
            this.lblPageTitle       = new System.Windows.Forms.Label();
            this.lblFromLbl         = new System.Windows.Forms.Label();
            this.dtpFrom            = new System.Windows.Forms.DateTimePicker();
            this.lblToLbl           = new System.Windows.Forms.Label();
            this.dtpTo              = new System.Windows.Forms.DateTimePicker();
            this.lblReportTypeLbl   = new System.Windows.Forms.Label();
            this.cmbReportType      = new System.Windows.Forms.ComboBox();
            this.btnGenerateReport  = new System.Windows.Forms.Button();
            this.btnExport          = new System.Windows.Forms.Button();

            this.tlpKpiCards        = new System.Windows.Forms.TableLayoutPanel();
            this.pnlKpiAppt         = new System.Windows.Forms.Panel();
            this.lblKpiApptIcon     = new System.Windows.Forms.Label();
            this.lblKpiApptTitle    = new System.Windows.Forms.Label();
            this.lblKpiApptValue    = new System.Windows.Forms.Label();
            this.pnlKpiRevenue      = new System.Windows.Forms.Panel();
            this.lblKpiRevIcon      = new System.Windows.Forms.Label();
            this.lblKpiRevTitle     = new System.Windows.Forms.Label();
            this.lblKpiRevenueValue = new System.Windows.Forms.Label();
            this.pnlKpiSpec         = new System.Windows.Forms.Panel();
            this.lblKpiSpecIcon     = new System.Windows.Forms.Label();
            this.lblKpiSpecTitle    = new System.Windows.Forms.Label();
            this.lblKpiSpecValue    = new System.Windows.Forms.Label();
            this.pnlKpiAttend       = new System.Windows.Forms.Panel();
            this.lblKpiAttendIcon   = new System.Windows.Forms.Label();
            this.lblKpiAttendTitle  = new System.Windows.Forms.Label();
            this.lblKpiAttendValue  = new System.Windows.Forms.Label();

            this.tlpContent         = new System.Windows.Forms.TableLayoutPanel();
            this.pnlChartCanvas     = new System.Windows.Forms.Panel();
            this.lblChartTitle      = new System.Windows.Forms.Label();

            this.dgvReportBreakdown = new System.Windows.Forms.DataGridView();
            this.colBrkName         = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colBrkAppts        = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colBrkCompleted    = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colBrkRevenue      = new System.Windows.Forms.DataGridViewTextBoxColumn();

            this.pnlTop.SuspendLayout();
            this.tlpKpiCards.SuspendLayout();
            this.pnlKpiAppt.SuspendLayout();
            this.pnlKpiRevenue.SuspendLayout();
            this.pnlKpiSpec.SuspendLayout();
            this.pnlKpiAttend.SuspendLayout();
            this.tlpContent.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.dgvReportBreakdown)).BeginInit();
            this.SuspendLayout();

            // pnlTop
            this.pnlTop.BackColor = System.Drawing.Color.White;
            this.pnlTop.Dock = System.Windows.Forms.DockStyle.Top;
            this.pnlTop.Height = 70;
            this.pnlTop.Controls.AddRange(new System.Windows.Forms.Control[] {
                this.lblPageTitle, this.lblFromLbl, this.dtpFrom,
                this.lblToLbl, this.dtpTo, this.lblReportTypeLbl,
                this.cmbReportType, this.btnGenerateReport, this.btnExport
            });

            this.lblPageTitle.AutoSize = true;
            this.lblPageTitle.Font = new System.Drawing.Font("Segoe UI", 13F, System.Drawing.FontStyle.Bold);
            this.lblPageTitle.ForeColor = System.Drawing.Color.FromArgb(30, 41, 59);
            this.lblPageTitle.Location = new System.Drawing.Point(12, 20);
            this.lblPageTitle.Text = "Reports && Clinic Statistics";

            this.lblFromLbl.AutoSize = true;
            this.lblFromLbl.Font = new System.Drawing.Font("Segoe UI", 8F);
            this.lblFromLbl.ForeColor = System.Drawing.Color.Gray;
            this.lblFromLbl.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
            this.lblFromLbl.Location = new System.Drawing.Point(467, 8);
            this.lblFromLbl.Text = "From:";

            this.dtpFrom.Font = new System.Drawing.Font("Segoe UI", 9F);
            this.dtpFrom.Format = System.Windows.Forms.DateTimePickerFormat.Short;
            this.dtpFrom.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
            this.dtpFrom.Location = new System.Drawing.Point(469, 26);
            this.dtpFrom.Size = new System.Drawing.Size(105, 25);
            this.dtpFrom.TabIndex = 0;
            this.dtpFrom.Value = System.DateTime.Today.AddMonths(-1);

            this.lblToLbl.AutoSize = true;
            this.lblToLbl.Font = new System.Drawing.Font("Segoe UI", 8F);
            this.lblToLbl.ForeColor = System.Drawing.Color.Gray;
            this.lblToLbl.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
            this.lblToLbl.Location = new System.Drawing.Point(581, 8);
            this.lblToLbl.Text = "To:";

            this.dtpTo.Font = new System.Drawing.Font("Segoe UI", 9F);
            this.dtpTo.Format = System.Windows.Forms.DateTimePickerFormat.Short;
            this.dtpTo.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
            this.dtpTo.Location = new System.Drawing.Point(583, 26);
            this.dtpTo.Size = new System.Drawing.Size(105, 25);
            this.dtpTo.TabIndex = 1;
            this.dtpTo.Value = System.DateTime.Today;

            this.lblReportTypeLbl.AutoSize = true;
            this.lblReportTypeLbl.Font = new System.Drawing.Font("Segoe UI", 8F);
            this.lblReportTypeLbl.ForeColor = System.Drawing.Color.Gray;
            this.lblReportTypeLbl.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
            this.lblReportTypeLbl.Location = new System.Drawing.Point(697, 8);
            this.lblReportTypeLbl.Text = "Report Type:";

            this.cmbReportType.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cmbReportType.Font = new System.Drawing.Font("Segoe UI", 9F);
            this.cmbReportType.Items.AddRange(new object[] {
                "Appointments by Specialty", "Revenue per Doctor (EGP)",
                "Doctor Workload", "Completed vs Cancelled"
            });
            this.cmbReportType.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
            this.cmbReportType.Location = new System.Drawing.Point(699, 26);
            this.cmbReportType.Size = new System.Drawing.Size(185, 25);
            this.cmbReportType.TabIndex = 2;
            this.cmbReportType.SelectedIndexChanged += new System.EventHandler(this.cmbReportType_SelectedIndexChanged);

            this.btnGenerateReport.BackColor = System.Drawing.Color.FromArgb(15, 118, 110);
            this.btnGenerateReport.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnGenerateReport.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold);
            this.btnGenerateReport.ForeColor = System.Drawing.Color.White;
            this.btnGenerateReport.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
            this.btnGenerateReport.Location = new System.Drawing.Point(892, 24);
            this.btnGenerateReport.Size = new System.Drawing.Size(140, 29);
            this.btnGenerateReport.TabIndex = 3;
            this.btnGenerateReport.Text = "Generate Report";
            this.btnGenerateReport.FlatAppearance.BorderSize = 0;
            this.btnGenerateReport.Click += new System.EventHandler(this.btnGenerateReport_Click);

            this.btnExport.BackColor = System.Drawing.Color.FromArgb(41, 128, 185);
            this.btnExport.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnExport.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold);
            this.btnExport.ForeColor = System.Drawing.Color.White;
            this.btnExport.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
            this.btnExport.Location = new System.Drawing.Point(1039, 24);
            this.btnExport.Size = new System.Drawing.Size(145, 29);
            this.btnExport.TabIndex = 4;
            this.btnExport.Text = "Export / Print Summary";
            this.btnExport.FlatAppearance.BorderSize = 0;
            this.btnExport.Click += new System.EventHandler(this.btnExport_Click);

            // KPI Cards Row: 4 equal 25% columns spanning the full width
            this.tlpKpiCards.BackColor = System.Drawing.Color.FromArgb(248, 250, 252);
            this.tlpKpiCards.Dock = System.Windows.Forms.DockStyle.Top;
            this.tlpKpiCards.Height = 90;
            this.tlpKpiCards.Padding = new System.Windows.Forms.Padding(12, 8, 12, 8);
            this.tlpKpiCards.ColumnCount = 4;
            this.tlpKpiCards.RowCount = 1;
            for (int c = 0; c < 4; c++)
                this.tlpKpiCards.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 25F));
            this.tlpKpiCards.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tlpKpiCards.Name = "tlpKpiCards";

            System.Action<System.Windows.Forms.Panel, System.Windows.Forms.Label, System.Windows.Forms.Label, System.Windows.Forms.Label,
                          string, string, string, System.Drawing.Color, int> buildCard =
            (panel, iconLbl, titleLbl, valLbl, icon, title, val, valColor, col) =>
            {
                const System.Windows.Forms.AnchorStyles stretch =
                    System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;

                panel.BackColor = System.Drawing.Color.White;
                panel.Margin = new System.Windows.Forms.Padding(4);
                panel.Size = new System.Drawing.Size(286, 66);

                iconLbl.Font = new System.Drawing.Font("Segoe UI", 11F, System.Drawing.FontStyle.Bold);
                iconLbl.ForeColor = valColor;
                iconLbl.Location = new System.Drawing.Point(10, 15);
                iconLbl.Size = new System.Drawing.Size(45, 40);
                iconLbl.Text = icon;

                titleLbl.Font = new System.Drawing.Font("Segoe UI", 7.5F, System.Drawing.FontStyle.Bold);
                titleLbl.ForeColor = System.Drawing.Color.Gray;
                titleLbl.Location = new System.Drawing.Point(60, 8);
                titleLbl.Size = new System.Drawing.Size(220, 18);
                titleLbl.Anchor = stretch;
                titleLbl.AutoEllipsis = true;
                titleLbl.Text = title;

                valLbl.Font = new System.Drawing.Font("Segoe UI", 15F, System.Drawing.FontStyle.Bold);
                valLbl.ForeColor = valColor;
                valLbl.Location = new System.Drawing.Point(60, 28);
                valLbl.Size = new System.Drawing.Size(220, 32);
                valLbl.Anchor = stretch;
                valLbl.AutoEllipsis = true;
                valLbl.Text = val;

                panel.Controls.AddRange(new System.Windows.Forms.Control[] { iconLbl, titleLbl, valLbl });
                panel.Dock = System.Windows.Forms.DockStyle.Fill;
                this.tlpKpiCards.Controls.Add(panel, col, 0);
            };

            buildCard(this.pnlKpiAppt,     this.lblKpiApptIcon,  this.lblKpiApptTitle,  this.lblKpiApptValue,
                      "APP", "TOTAL APPOINTMENTS",      "0",         System.Drawing.Color.FromArgb(15, 118, 110),  0);
            buildCard(this.pnlKpiRevenue,  this.lblKpiRevIcon,   this.lblKpiRevTitle,   this.lblKpiRevenueValue,
                      "REV", "EST. REVENUE (COMPLETED)", "0 EGP",  System.Drawing.Color.FromArgb(39, 174, 96),   1);
            buildCard(this.pnlKpiSpec,     this.lblKpiSpecIcon,  this.lblKpiSpecTitle,  this.lblKpiSpecValue,
                      "TOP", "MOST VISITED SPECIALTY",  "-",  System.Drawing.Color.FromArgb(142, 68, 173),  2);
            buildCard(this.pnlKpiAttend,   this.lblKpiAttendIcon, this.lblKpiAttendTitle, this.lblKpiAttendValue,
                      "ATT", "COMPLETED / CANCELLED",   "0 / 0",         System.Drawing.Color.FromArgb(41, 128, 185),  3);

            // Content area: chart (58%) on the left, breakdown grid (42%) on the right
            this.tlpContent.BackColor = System.Drawing.Color.FromArgb(248, 250, 252);
            this.tlpContent.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tlpContent.Padding = new System.Windows.Forms.Padding(12, 0, 12, 12);
            this.tlpContent.ColumnCount = 2;
            this.tlpContent.RowCount = 1;
            this.tlpContent.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 58F));
            this.tlpContent.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 42F));
            this.tlpContent.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tlpContent.Name = "tlpContent";
            this.tlpContent.Controls.Add(this.pnlChartCanvas, 0, 0);
            this.tlpContent.Controls.Add(this.dgvReportBreakdown, 1, 0);

            // Chart Panel
            this.pnlChartCanvas.BackColor = System.Drawing.Color.White;
            this.pnlChartCanvas.Dock = System.Windows.Forms.DockStyle.Fill;
            this.pnlChartCanvas.Margin = new System.Windows.Forms.Padding(4);
            this.pnlChartCanvas.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.pnlChartCanvas.Name = "pnlChartCanvas";
            this.pnlChartCanvas.Paint += new System.Windows.Forms.PaintEventHandler(this.pnlChartCanvas_Paint);
            this.pnlChartCanvas.Resize += new System.EventHandler(this.pnlChartCanvas_Resize);

            // Specialty & Doctor breakdown grid
            this.dgvReportBreakdown.AllowUserToAddRows = false;
            this.dgvReportBreakdown.AllowUserToDeleteRows = false;
            this.dgvReportBreakdown.AllowUserToResizeRows = false;
            this.dgvReportBreakdown.ReadOnly = true;
            this.dgvReportBreakdown.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect;
            this.dgvReportBreakdown.MultiSelect = false;
            this.dgvReportBreakdown.AutoSizeColumnsMode = System.Windows.Forms.DataGridViewAutoSizeColumnsMode.Fill;
            this.dgvReportBreakdown.BackgroundColor = System.Drawing.Color.White;
            this.dgvReportBreakdown.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.dgvReportBreakdown.RowHeadersVisible = false;
            this.dgvReportBreakdown.Dock = System.Windows.Forms.DockStyle.Fill;
            this.dgvReportBreakdown.Margin = new System.Windows.Forms.Padding(4);
            this.dgvReportBreakdown.Name = "dgvReportBreakdown";

            hdrStyle.BackColor = System.Drawing.Color.FromArgb(30, 41, 59);
            hdrStyle.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold);
            hdrStyle.ForeColor = System.Drawing.Color.White;
            hdrStyle.Padding = new System.Windows.Forms.Padding(6);
            this.dgvReportBreakdown.ColumnHeadersDefaultCellStyle = hdrStyle;
            this.dgvReportBreakdown.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            this.dgvReportBreakdown.ColumnHeadersHeight = 36;
            this.dgvReportBreakdown.EnableHeadersVisualStyles = false;

            altStyle.BackColor = System.Drawing.Color.FromArgb(248, 250, 252);
            this.dgvReportBreakdown.AlternatingRowsDefaultCellStyle = altStyle;
            this.dgvReportBreakdown.RowTemplate.Height = 30;

            this.colBrkName.Name = "colBrkName";           this.colBrkName.HeaderText = "Specialty / Doctor"; this.colBrkName.FillWeight = 170;
            this.colBrkAppts.Name = "colBrkAppts";         this.colBrkAppts.HeaderText = "Appointments";       this.colBrkAppts.FillWeight = 90;
            this.colBrkCompleted.Name = "colBrkCompleted"; this.colBrkCompleted.HeaderText = "Completed";        this.colBrkCompleted.FillWeight = 80;
            this.colBrkRevenue.Name = "colBrkRevenue";     this.colBrkRevenue.HeaderText = "Revenue (EGP)";    this.colBrkRevenue.FillWeight = 100;
            this.colBrkAppts.DefaultCellStyle.Alignment     = System.Windows.Forms.DataGridViewContentAlignment.MiddleCenter;
            this.colBrkCompleted.DefaultCellStyle.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleCenter;
            this.colBrkRevenue.DefaultCellStyle.Alignment   = System.Windows.Forms.DataGridViewContentAlignment.MiddleRight;

            this.dgvReportBreakdown.Columns.AddRange(new System.Windows.Forms.DataGridViewColumn[] {
                this.colBrkName, this.colBrkAppts, this.colBrkCompleted, this.colBrkRevenue
            });

            // FrmReports
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.BackColor = System.Drawing.Color.FromArgb(248, 250, 252);
            this.ClientSize = new System.Drawing.Size(1200, 580);
            this.Controls.Add(this.tlpContent);
            this.Controls.Add(this.tlpKpiCards);
            this.Controls.Add(this.pnlTop);
            this.Name = "FrmReports";
            this.Text = "Reports & Statistics";
            this.Load += new System.EventHandler(this.FrmReports_Load);

            this.pnlTop.ResumeLayout(false);
            this.pnlTop.PerformLayout();
            this.tlpKpiCards.ResumeLayout(false);
            this.pnlKpiAppt.ResumeLayout(false);
            this.pnlKpiRevenue.ResumeLayout(false);
            this.pnlKpiSpec.ResumeLayout(false);
            this.pnlKpiAttend.ResumeLayout(false);
            this.tlpContent.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.dgvReportBreakdown)).EndInit();
            this.ResumeLayout(false);
        }

        private System.Windows.Forms.Panel pnlTop;
        private System.Windows.Forms.Label lblPageTitle;
        private System.Windows.Forms.Label lblFromLbl;
        private System.Windows.Forms.DateTimePicker dtpFrom;
        private System.Windows.Forms.Label lblToLbl;
        private System.Windows.Forms.DateTimePicker dtpTo;
        private System.Windows.Forms.Label lblReportTypeLbl;
        private System.Windows.Forms.ComboBox cmbReportType;
        private System.Windows.Forms.Button btnGenerateReport;
        private System.Windows.Forms.Button btnExport;

        private System.Windows.Forms.TableLayoutPanel tlpKpiCards;
        private System.Windows.Forms.Panel pnlKpiAppt;
        private System.Windows.Forms.Label lblKpiApptIcon;
        private System.Windows.Forms.Label lblKpiApptTitle;
        private System.Windows.Forms.Label lblKpiApptValue;
        private System.Windows.Forms.Panel pnlKpiRevenue;
        private System.Windows.Forms.Label lblKpiRevIcon;
        private System.Windows.Forms.Label lblKpiRevTitle;
        private System.Windows.Forms.Label lblKpiRevenueValue;
        private System.Windows.Forms.Panel pnlKpiSpec;
        private System.Windows.Forms.Label lblKpiSpecIcon;
        private System.Windows.Forms.Label lblKpiSpecTitle;
        private System.Windows.Forms.Label lblKpiSpecValue;
        private System.Windows.Forms.Panel pnlKpiAttend;
        private System.Windows.Forms.Label lblKpiAttendIcon;
        private System.Windows.Forms.Label lblKpiAttendTitle;
        private System.Windows.Forms.Label lblKpiAttendValue;

        private System.Windows.Forms.TableLayoutPanel tlpContent;
        private System.Windows.Forms.Panel pnlChartCanvas;
        private System.Windows.Forms.Label lblChartTitle;

        private System.Windows.Forms.DataGridView dgvReportBreakdown;
        private System.Windows.Forms.DataGridViewTextBoxColumn colBrkName;
        private System.Windows.Forms.DataGridViewTextBoxColumn colBrkAppts;
        private System.Windows.Forms.DataGridViewTextBoxColumn colBrkCompleted;
        private System.Windows.Forms.DataGridViewTextBoxColumn colBrkRevenue;
    }
}
