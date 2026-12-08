using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using ClinicManagementSystem.DAL;
using ClinicManagementSystem.Database;
using ClinicManagementSystem.Models;
using ClinicManagementSystem.Services;
using ClinicManagementSystem.UI;
using Microsoft.Data.SqlClient;

namespace ClinicManagementSystem.Forms
{
    public partial class FrmReports : Form, IModuleScreen
    {
        private static readonly Color Slate = Theme.TextPrimary;
        private static readonly Color[] BarColors = Theme.ChartColors;

        private readonly AppointmentDAL _dal = new AppointmentDAL();
        private BindingSource _reportBindingSource;
        private ClinicReport _report;
        private DateTime _reportFrom, _reportTo;
        private bool _loading = false;
        private Font _headerRowFont;   // created once, disposed with the form
        private DataSet _reportData;   // disconnected container of the report's DataTables
        private Label lblKpiAvgFeeValue;   // 5th KPI card, created in code

        // "Export full history" background job (bar created in code, see CreateExportBar)
        private Panel pnlExportBar;
        private Button btnExportHistory, btnCancelExport;
        private ProgressBar prgExport;
        private Label lblExportPercent, lblExportStatus;
        private CancellationTokenSource _exportCts;   // non-null while an export runs

        public FrmReports()
        {
            InitializeComponent();
            CreateAverageFeeKpiCard();
            CreateExportBar();
            FormClosed += (s, e) => _headerRowFont?.Dispose();
            FormClosed += (s, e) => _exportCts?.Cancel();   // logout/close during an export: stop it (partial file is removed)
            typeof(Panel).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)
                         ?.SetValue(pnlChartCanvas, true);
            Theme.BatchLayout(ApplyTheme, this, pnlTop, tlpKpiCards, tlpContent);
        }

        // ── Look only: toolbar, KPI cards, chart frame and grid (no behaviour) ──
        private void ApplyTheme()
        {
            DoubleBuffered = true;
            BackColor = Theme.Background;
            Padding = new Padding(Theme.S(this, 24), Theme.S(this, 4), Theme.S(this, 24), Theme.S(this, 20));

            Theme.StyleInput(dtpFrom, dtpTo, cmbReportType);
            Theme.StylePrimaryButton(btnGenerateReport);
            Theme.StyleSecondaryButton(btnExport);
            Theme.UseToolbarLayout(pnlTop, lblPageTitle, null,
                Theme.Field(lblFromLbl, dtpFrom, 140),
                Theme.Field(lblToLbl, dtpTo, 140),
                Theme.Field(lblReportTypeLbl, cmbReportType, 230),
                Theme.Item(btnGenerateReport), Theme.Item(btnExport));

            Theme.StyleKpiStrip(tlpKpiCards, 100);
            Theme.StyleKpiCard(pnlKpiAppt, lblKpiApptTitle, lblKpiApptValue, Theme.Primary, lblKpiApptIcon);
            Theme.StyleKpiCard(pnlKpiRevenue, lblKpiRevTitle, lblKpiRevenueValue, Theme.Success, lblKpiRevIcon);
            Theme.StyleKpiCard(pnlKpiSpec, lblKpiSpecTitle, lblKpiSpecValue, Theme.Info, lblKpiSpecIcon);
            Theme.StyleKpiCard(pnlKpiAttend, lblKpiAttendTitle, lblKpiAttendValue, Theme.PrimaryHover, lblKpiAttendIcon);
            var avgCard = (Panel)lblKpiAvgFeeValue.Parent;
            Label avgIcon = avgCard.Controls.OfType<Label>().First(l => l.Text == "AVG");
            Label avgTitle = avgCard.Controls.OfType<Label>().First(l => l.Text == "AVG FEE (COMPLETED)");
            Theme.StyleKpiCard(avgCard, avgTitle, lblKpiAvgFeeValue, Theme.Warning, avgIcon);

            tlpContent.BackColor = Theme.Background;
            tlpContent.Padding = Padding.Empty;
            pnlChartCanvas.Margin = new Padding(0, 0, Theme.S(this, 8), 0);
            dgvReportBreakdown.Margin = new Padding(Theme.S(this, 8), 0, 0, 0);
            pnlChartCanvas.BorderStyle = BorderStyle.None;
            Theme.AddBorder(pnlChartCanvas);   // drawn after the chart's own Paint handler
            Theme.StyleGrid(dgvReportBreakdown);
            Theme.AttachGridMessage(dgvReportBreakdown, "No appointments in this date range");
            // Give the breakdown table enough room for its four columns; on small screens it gets half.
            void SplitContent()
            {
                bool narrow = tlpContent.Width < Theme.S(this, 1250);
                tlpContent.ColumnStyles[0].Width = narrow ? 48F : 54F;
                tlpContent.ColumnStyles[1].Width = narrow ? 52F : 46F;
            }
            tlpContent.SizeChanged += (s, e) => SplitContent();
            SplitContent();
            Theme.UseCompactColumns(dgvReportBreakdown, colBrkAppts, colBrkCompleted, colBrkRevenue);
        }

        private void pnlChartCanvas_Resize(object sender, EventArgs e) => pnlChartCanvas.Invalidate();

        private async void FrmReports_Load(object sender, EventArgs e)
        {
            if (DesignMode) return;

            ConfigureGridColumns();

            cmbReportType.SelectedIndex = 0;
            foreach (DateTimePicker dtp in new[] { dtpFrom, dtpTo })
            {
                dtp.MinDate = new DateTime(2000, 1, 1);
                dtp.MaxDate = new DateTime(2035, 12, 31);
            }
            dtpFrom.Value = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(-1);
            dtpTo.Value = DateTime.Today.AddDays(7);
            await LoadReportsAsync();
        }

        private void ConfigureGridColumns()
        {
            dgvReportBreakdown.AutoGenerateColumns = false;
            colBrkName.DataPropertyName = "Name";
            colBrkAppts.DataPropertyName = "Appointments";
            colBrkCompleted.DataPropertyName = "Completed";
            colBrkRevenue.DataPropertyName = "Revenue";
        }

        // ── Data Access: Connected (ExecuteScalar) & Disconnected (SqlDataAdapter + DataTable + BindingSource) ──
        private async Task LoadReportsAsync()
        {
            if (_loading) return;

            DateTime from = dtpFrom.Value.Date;
            DateTime to = dtpTo.Value.Date;
            if (from > to)
            {
                MessageBox.Show("'From' date must be on or before the 'To' date.", "Invalid Date Range",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _loading = true;
            btnGenerateReport.Enabled = false;
            btnExport.Enabled = false;
            UseWaitCursor = true;

            try
            {
                var (report, data) = await Task.Run(() => QueryReport(from, to));   // SQL off the UI thread
                if (IsDisposed) return;
                _reportFrom = from;
                _reportTo = to;
                _report = report;
                _reportData = data;

                BindKpis(_report.Summary);
                BindTableWithBindingSource(_report.Doctors);
                pnlChartCanvas.Invalidate();
            }
            catch (SqlException ex)
            {
                HandleSqlException(ex, "Generating Report");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not generate report:\n" + DatabaseHelper.FriendlyMessage(ex), "Database Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _loading = false;
                if (!IsDisposed)
                {
                    btnGenerateReport.Enabled = true;
                    btnExport.Enabled = _report != null;
                    UseWaitCursor = false;
                }
            }
        }

        /// <summary>
        /// All of the report's SQL (connected ExecuteScalar KPIs + disconnected SqlDataAdapter/DataSet tables).
        /// Runs on a worker thread (Task.Run in LoadReportsAsync), so it touches no controls.
        /// </summary>
        private static (ClinicReport report, DataSet data) QueryReport(DateTime from, DateTime to)
        {
            var report = new ClinicReport();
            using (var conn = new SqlConnection(DatabaseHelper.ConnectionString))
            {
                conn.Open();

                // 1. Connected Access: ExecuteScalar for single-value KPI counts & revenue sums
                string kpiApptSql = "SELECT COUNT(1) FROM Appointments WHERE AppointmentDate BETWEEN @from AND @to;";
                using (var cmdAppt = new SqlCommand(kpiApptSql, conn))
                {
                    cmdAppt.Parameters.Add("@from", SqlDbType.Date).Value = from;
                    cmdAppt.Parameters.Add("@to", SqlDbType.Date).Value = to;
                    report.Summary.TotalAppointments = Convert.ToInt32(cmdAppt.ExecuteScalar());
                }

                string kpiCompSql = "SELECT COUNT(1) FROM Appointments WHERE Status = 'Completed' AND AppointmentDate BETWEEN @from AND @to;";
                using (var cmdComp = new SqlCommand(kpiCompSql, conn))
                {
                    cmdComp.Parameters.Add("@from", SqlDbType.Date).Value = from;
                    cmdComp.Parameters.Add("@to", SqlDbType.Date).Value = to;
                    report.Summary.Completed = Convert.ToInt32(cmdComp.ExecuteScalar());
                }

                string kpiCancSql = "SELECT COUNT(1) FROM Appointments WHERE Status = 'Cancelled' AND AppointmentDate BETWEEN @from AND @to;";
                using (var cmdCanc = new SqlCommand(kpiCancSql, conn))
                {
                    cmdCanc.Parameters.Add("@from", SqlDbType.Date).Value = from;
                    cmdCanc.Parameters.Add("@to", SqlDbType.Date).Value = to;
                    report.Summary.Cancelled = Convert.ToInt32(cmdCanc.ExecuteScalar());
                }

                string kpiRevSql = @"
                    SELECT ISNULL(SUM(d.ConsultationFee), 0)
                    FROM   Appointments a
                    JOIN   Doctors d ON d.DoctorId = a.DoctorId
                    WHERE  a.Status = 'Completed' AND a.AppointmentDate BETWEEN @from AND @to;";
                using (var cmdRev = new SqlCommand(kpiRevSql, conn))
                {
                    cmdRev.Parameters.Add("@from", SqlDbType.Date).Value = from;
                    cmdRev.Parameters.Add("@to", SqlDbType.Date).Value = to;
                    report.Summary.RevenueEgp = Convert.ToDecimal(cmdRev.ExecuteScalar());
                }

                // AVG: average consultation fee of completed visits (returns NULL when there are none)
                string kpiAvgSql = @"
                    SELECT AVG(CAST(d.ConsultationFee AS DECIMAL(10,2)))
                    FROM   Appointments a
                    JOIN   Doctors d ON d.DoctorId = a.DoctorId
                    WHERE  a.Status = 'Completed' AND a.AppointmentDate BETWEEN @from AND @to;";
                using (var cmdAvg = new SqlCommand(kpiAvgSql, conn))
                {
                    cmdAvg.Parameters.Add("@from", SqlDbType.Date).Value = from;
                    cmdAvg.Parameters.Add("@to", SqlDbType.Date).Value = to;
                    object avg = cmdAvg.ExecuteScalar();
                    report.Summary.AverageFeeEgp = avg == null || avg == DBNull.Value
                        ? (decimal?)null
                        : Convert.ToDecimal(avg);
                }

                // 2. Disconnected Access: SqlDataAdapter + DataSet + BindingSource for tabular records.
                //    A DataSet is an in-memory container of several DataTables (disconnected from the
                //    database once filled). Each SqlDataAdapter below fills its own named table in it.
                var ds = new DataSet("ClinicReport");
                string query = @"
                    SELECT d.DoctorId, d.FullName AS DoctorName, d.Specialty,
                           COUNT(a.AppointmentId)                                         AS Total,
                           SUM(CASE WHEN a.Status = 'Completed' THEN 1 ELSE 0 END)        AS Completed,
                           SUM(CASE WHEN a.Status = 'Cancelled' THEN 1 ELSE 0 END)        AS Cancelled,
                           SUM(CASE WHEN a.Status = 'Completed' THEN d.ConsultationFee ELSE 0 END) AS Revenue
                    FROM   Appointments a
                    JOIN   Doctors d ON d.DoctorId = a.DoctorId
                    WHERE  a.AppointmentDate BETWEEN @from AND @to
                    GROUP  BY d.DoctorId, d.FullName, d.Specialty
                    ORDER  BY Total DESC, d.FullName;";

                using (var cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.Add("@from", SqlDbType.Date).Value = from;
                    cmd.Parameters.Add("@to", SqlDbType.Date).Value = to;

                    using (var adapter = new SqlDataAdapter(cmd))
                    {
                        adapter.Fill(ds, "DoctorBreakdown");
                        DataTable rawDt = ds.Tables["DoctorBreakdown"];

                        report.Doctors.Clear();
                        foreach (DataRow row in rawDt.Rows)
                        {
                            report.Doctors.Add(new DoctorReportRow
                            {
                                DoctorName   = row["DoctorName"].ToString(),
                                Specialty    = row["Specialty"].ToString(),
                                Appointments = Convert.ToInt32(row["Total"]),
                                Completed    = Convert.ToInt32(row["Completed"]),
                                Cancelled    = Convert.ToInt32(row["Cancelled"]),
                                RevenueEgp   = Convert.ToDecimal(row["Revenue"])
                            });
                        }
                    }
                }

                // Second table in the same DataSet: appointments per status (feeds the "by Outcome" chart)
                string statusSql = @"
                    SELECT Status, COUNT(1) AS Total
                    FROM   Appointments
                    WHERE  AppointmentDate BETWEEN @from AND @to
                    GROUP  BY Status;";
                using (var cmdStatus = new SqlCommand(statusSql, conn))
                {
                    cmdStatus.Parameters.Add("@from", SqlDbType.Date).Value = from;
                    cmdStatus.Parameters.Add("@to", SqlDbType.Date).Value = to;
                    using (var adapter = new SqlDataAdapter(cmdStatus))
                        adapter.Fill(ds, "ByStatus");
                }

                return (report, ds);
            }
        }


        private void BindKpis(ReportSummary s)
        {
            lblKpiApptValue.Text    = s.TotalAppointments.ToString("N0");
            lblKpiRevenueValue.Text = s.RevenueEgp.ToString("N0") + " EGP";
            lblKpiAttendValue.Text  = $"{s.Completed} / {s.Cancelled}";

            var top = SpecialtyTotals().FirstOrDefault();
            lblKpiSpecValue.Text = top.Value > 0 ? top.Key : "—";

            lblKpiAvgFeeValue.Text = s.AverageFeeEgp.HasValue ? s.AverageFeeEgp.Value.ToString("N2") + " EGP" : "—";
        }

        // 5th KPI card, built in code (not in the Designer) with the same look as the other four cards.
        private void CreateAverageFeeKpiCard()
        {
            Color valColor = Color.FromArgb(230, 126, 34);
            const AnchorStyles stretch = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            var panel = new Panel { BackColor = Color.White, Margin = new Padding(4), Size = new Size(286, 66), Dock = DockStyle.Fill };
            var iconLbl = new Label
            {
                Font = new Font("Segoe UI", 11F, FontStyle.Bold), ForeColor = valColor,
                Location = new Point(10, 15), Size = new Size(45, 40), Text = "AVG"
            };
            var titleLbl = new Label
            {
                Font = new Font("Segoe UI", 7.5F, FontStyle.Bold), ForeColor = Color.Gray,
                Location = new Point(60, 8), Size = new Size(220, 18), Anchor = stretch, AutoEllipsis = true,
                Text = "AVG FEE (COMPLETED)"
            };
            lblKpiAvgFeeValue = new Label
            {
                Font = new Font("Segoe UI", 15F, FontStyle.Bold), ForeColor = valColor,
                Location = new Point(60, 28), Size = new Size(220, 32), Anchor = stretch, AutoEllipsis = true,
                Text = "—"
            };
            panel.Controls.AddRange(new Control[] { iconLbl, titleLbl, lblKpiAvgFeeValue });

            tlpKpiCards.SuspendLayout();
            tlpKpiCards.ColumnCount = 5;
            tlpKpiCards.ColumnStyles.Clear();
            for (int c = 0; c < 5; c++)
                tlpKpiCards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));
            tlpKpiCards.Controls.Add(panel, 4, 0);
            tlpKpiCards.ResumeLayout();
        }

        // ── Export full appointment history: background job with progress + cancel ──
        private void CreateExportBar()
        {
            int S(int px) => Theme.S(this, px);
            pnlExportBar = new Panel { Dock = DockStyle.Bottom, Height = S(64), Padding = new Padding(S(16), S(12), S(16), S(12)) };
            Theme.MakeCard(pnlExportBar);
            var row = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1, BackColor = Theme.Surface };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(280)));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(56)));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            btnExportHistory = new Button { Name = "btnExportHistory", Text = "Export Full History…", Margin = new Padding(0, 0, S(10), 0) };
            btnCancelExport = new Button { Name = "btnCancelExport", Text = "Cancel", Enabled = false, Margin = new Padding(0, 0, S(16), 0) };
            Theme.StylePrimaryButton(btnExportHistory);
            Theme.StyleSecondaryButton(btnCancelExport);
            Theme.SizeButtonToText(btnExportHistory, 150);
            Theme.SizeButtonToText(btnCancelExport, 90);
            prgExport = new ProgressBar
            {
                Name = "prgExport", Minimum = 0, Maximum = 100, Style = ProgressBarStyle.Continuous,
                Dock = DockStyle.Fill, Margin = new Padding(0, S(10), S(10), S(10))
            };
            lblExportPercent = new Label { Name = "lblExportPercent", Text = "", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Font = Theme.FieldLabel, ForeColor = Theme.TextPrimary };
            lblExportStatus = new Label { Name = "lblExportStatus", Text = "Ready", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
            Theme.StyleLabelMuted(lblExportStatus);
            row.Controls.Add(btnExportHistory, 0, 0);
            row.Controls.Add(btnCancelExport, 1, 0);
            row.Controls.Add(prgExport, 2, 0);
            row.Controls.Add(lblExportPercent, 3, 0);
            row.Controls.Add(lblExportStatus, 4, 0);
            pnlExportBar.Controls.Add(row);
            btnExportHistory.Click += btnExportHistory_Click;
            btnCancelExport.Click += btnCancelExport_Click;

            // A gap above the bar; added before the bar so the bar docks at the very bottom.
            Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = S(12), BackColor = Theme.Background });
            Controls.Add(pnlExportBar);
        }

        /// <summary>
        /// Exports every appointment ever booked. All the slow work runs in the background, so the window
        /// stays movable and the other modules stay usable meanwhile:
        ///   Processing   async ADO.NET load, then the parallel totals (Task.Run + Parallel.ForEach)
        ///   In progress  rows written one by one on a worker thread, progress reported via IProgress&lt;int&gt;
        ///   Completed / Cancelled / Failed, then the controls are restored and a new export can start.
        /// The file is written as "name.csv.part" and renamed at the end, so a cancelled or failed export
        /// deletes only its own partial file and never damages an existing file.
        /// </summary>
        private async void btnExportHistory_Click(object sender, EventArgs e)
        {
            if (_exportCts != null) return;   // one export at a time

            string path;
            using (var dlg = new SaveFileDialog
            {
                Title = "Export Full Appointment History",
                Filter = "CSV file (*.csv)|*.csv",
                FileName = $"MUST_Clinic_Appointment_History_{DateTime.Now:yyyyMMdd_HHmm}.csv"
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                path = dlg.FileName;
            }
            string partPath = path + ".part";

            _exportCts = new CancellationTokenSource();
            CancellationToken token = _exportCts.Token;
            btnExportHistory.Enabled = false;
            btnCancelExport.Enabled = true;
            prgExport.Value = 0;
            lblExportPercent.Text = "0%";
            SetExportStatus("Processing: loading the appointment history…", Theme.TextMuted);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            bool completed = false;
            try
            {
                List<HistoryRow> rows = await HistoryExportService.LoadAsync(token);

                SetExportStatus($"Processing: calculating totals for {rows.Count} rows in parallel…", Theme.TextMuted);
                HistoryTotals totals = await Task.Run(() => HistoryExportService.ComputeTotals(rows, token), token);

                // Progress<T> is created here, on the UI thread, so it remembers this thread and runs the
                // callback on it: the worker only calls Report(n) and never touches a control itself.
                int total = rows.Count;
                IProgress<int> progress = new Progress<int>(done => ShowExportProgress(done, total));
                await HistoryExportService.WriteCsvAsync(partPath, rows, totals, progress, token);

                token.ThrowIfCancellationRequested();
                File.Move(partPath, path, overwrite: true);
                completed = true;
                if (IsDisposed) return;
                prgExport.Value = 100;
                lblExportPercent.Text = "100%";
                SetExportStatus($"Completed: {total} rows → {Path.GetFileName(path)} in {clock.Elapsed.TotalSeconds:0.0} s.  " +
                                TotalsSummary(totals), Theme.Success);
            }
            catch (OperationCanceledException)
            {
                DeletePartialFile(partPath);
                SetExportStatus("Cancelled: export stopped by the user; the partial file was deleted.", Theme.Warning);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SqlException ||
                                       ex is InvalidOperationException || ex is NotSupportedException || ex is ArgumentException)
            {
                DeletePartialFile(partPath);
                string reason = ex is SqlException sql ? DatabaseHelper.TranslateSqlException(sql) : ex.Message;
                SetExportStatus("Failed: " + reason, Theme.Danger);
            }
            finally
            {
                _exportCts.Dispose();
                _exportCts = null;
                if (!IsDisposed)
                {
                    btnExportHistory.Enabled = true;
                    btnCancelExport.Enabled = false;
                    if (!completed)
                    {
                        prgExport.Value = 0;
                        lblExportPercent.Text = "";
                    }
                }
            }
        }

        private void btnCancelExport_Click(object sender, EventArgs e)
        {
            if (_exportCts == null) return;
            btnCancelExport.Enabled = false;
            SetExportStatus("Cancelling…", Theme.Warning);
            _exportCts.Cancel();   // the worker sees it at its next ThrowIfCancellationRequested / Task.Delay
        }

        /// <summary>Runs on the UI thread (posted by Progress&lt;int&gt;).</summary>
        private void ShowExportProgress(int done, int total)
        {
            if (IsDisposed || _exportCts == null || _exportCts.IsCancellationRequested) return;
            int pct = total == 0 ? 100 : (int)Math.Round(done * 100.0 / total);
            prgExport.Value = Math.Min(100, Math.Max(0, pct));
            lblExportPercent.Text = pct + "%";
            SetExportStatus($"In progress: {done} / {total} rows ({pct}%)", Theme.PrimaryHover);
        }

        private void SetExportStatus(string text, Color color)
        {
            if (IsDisposed) return;
            lblExportStatus.Text = text;
            lblExportStatus.ForeColor = color;
        }

        private static string TotalsSummary(HistoryTotals t) =>
            string.Join("  ·  ", t.CountByStatus.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value}")) +
            $"  ·  Revenue {t.Revenue:N0} EGP";

        private static void DeletePartialFile(string partPath)
        {
            try
            {
                if (File.Exists(partPath)) File.Delete(partPath);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                System.Diagnostics.Debug.WriteLine("[FrmReports] partial export not deleted: " + ex.Message);
            }
        }

        // ── Disconnected Access: DataTable + BindingSource for Breakdown Grid ─
        private void BindTableWithBindingSource(List<DoctorReportRow> rows)
        {
            DataTable displayTable = new DataTable();
            displayTable.Columns.Add("Name", typeof(string));
            displayTable.Columns.Add("Appointments", typeof(string));
            displayTable.Columns.Add("Completed", typeof(string));
            displayTable.Columns.Add("Revenue", typeof(string));
            displayTable.Columns.Add("IsHeader", typeof(bool));

            var groups = rows.GroupBy(r => r.Specialty)
                             .OrderByDescending(g => g.Sum(r => r.Appointments));

            foreach (var g in groups)
            {
                displayTable.Rows.Add(
                    g.Key,
                    g.Sum(r => r.Appointments).ToString("N0"),
                    g.Sum(r => r.Completed).ToString("N0"),
                    g.Sum(r => r.RevenueEgp).ToString("N0"),
                    true);

                foreach (DoctorReportRow r in g.OrderByDescending(r => r.Appointments))
                {
                    displayTable.Rows.Add(
                        "      " + r.DoctorName,
                        r.Appointments.ToString("N0"),
                        r.Completed.ToString("N0"),
                        r.RevenueEgp.ToString("N0"),
                        false);
                }
            }

            _reportBindingSource = new BindingSource();
            _reportBindingSource.DataSource = displayTable;
            dgvReportBreakdown.DataSource = _reportBindingSource;

            // Apply header styling to specialty summary rows
            for (int i = 0; i < displayTable.Rows.Count; i++)
            {
                if ((bool)displayTable.Rows[i]["IsHeader"])
                {
                    DataGridViewRow row = dgvReportBreakdown.Rows[i];
                    row.DefaultCellStyle.Font = _headerRowFont ??= new Font(dgvReportBreakdown.Font, FontStyle.Bold);
                    row.DefaultCellStyle.BackColor = Theme.ReadOnlyBg;
                    row.DefaultCellStyle.ForeColor = Slate;
                }
            }
        }

        private List<KeyValuePair<string, int>> SpecialtyTotals() =>
            (_report?.Doctors ?? new List<DoctorReportRow>())
                .GroupBy(r => r.Specialty)
                .Select(g => new KeyValuePair<string, int>(g.Key, g.Sum(r => r.Appointments)))
                .OrderByDescending(kv => kv.Value)
                .ToList();

        private static string ShortDoctor(string name) =>
            name != null && name.StartsWith("Dr. ") ? name.Substring(4) : name ?? "";

        private (string title, string yAxis, string xAxis, bool money, List<KeyValuePair<string, double>> data) ChartSeries()
        {
            var doctors = _report?.Doctors ?? new List<DoctorReportRow>();
            switch (cmbReportType.SelectedIndex)
            {
                case 1:
                    return ("Estimated Revenue per Doctor (EGP)", "Revenue (EGP)", "Doctor", true,
                        doctors.OrderByDescending(d => d.RevenueEgp)
                               .Select(d => new KeyValuePair<string, double>(ShortDoctor(d.DoctorName), (double)d.RevenueEgp)).ToList());
                case 2:
                    return ("Doctor Workload (Appointments)", "Appointments", "Doctor", false,
                        doctors.Select(d => new KeyValuePair<string, double>(ShortDoctor(d.DoctorName), d.Appointments)).ToList());
                case 3:
                    // Read from the "ByStatus" DataTable inside the report DataSet
                    var byStatus = _reportData?.Tables["ByStatus"]?.Rows.Cast<DataRow>().ToList() ?? new List<DataRow>();
                    int completed = byStatus.Where(r => (string)r["Status"] == "Completed").Sum(r => Convert.ToInt32(r["Total"]));
                    int cancelled = byStatus.Where(r => (string)r["Status"] == "Cancelled").Sum(r => Convert.ToInt32(r["Total"]));
                    int open = byStatus.Sum(r => Convert.ToInt32(r["Total"])) - completed - cancelled;
                    return ("Appointments by Outcome", "Appointments", "Status", false,
                        new List<KeyValuePair<string, double>>
                        {
                            new KeyValuePair<string, double>("Completed", completed),
                            new KeyValuePair<string, double>("Cancelled", cancelled),
                            new KeyValuePair<string, double>("Open / Upcoming", open)
                        });
                default:
                    return ("Appointments by Medical Specialty", "Appointments", "Specialty", false,
                        SpecialtyTotals().Select(kv => new KeyValuePair<string, double>(kv.Key, kv.Value)).ToList());
            }
        }

        // ── GDI+ bar chart ────────────────────────────────────────────────────
        private void pnlChartCanvas_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                Rectangle bounds = pnlChartCanvas.ClientRectangle;
                g.Clear(Color.White);

                var series = ChartSeries();

                using (var titleFont = new Font("Segoe UI", 10.5F, FontStyle.Bold))
                using (var subFont = new Font("Segoe UI", 8F))
                using (var darkBrush = new SolidBrush(Slate))
                using (var grayBrush = new SolidBrush(Color.Gray))
                {
                    g.DrawString(series.title, titleFont, darkBrush, 12, 8);
                    string range = _report == null ? "Loading..." : $"{_reportFrom:dd MMM yyyy} – {_reportTo:dd MMM yyyy}";
                    g.DrawString(range, subFont, grayBrush, 12, 26);
                }

                const int topMargin = 45, bottomMargin = 55, leftMargin = 78, rightMargin = 20;
                int chartPlotHeight = bounds.Height - topMargin - bottomMargin;
                var plot = new Rectangle(leftMargin, topMargin, bounds.Width - leftMargin - rightMargin, chartPlotHeight);
                if (plot.Width < 50 || plot.Height < 40) return;

                if (series.data.Count == 0 || series.data.All(d => d.Value <= 0))
                {
                    using (var f = new Font("Segoe UI", 10F, FontStyle.Italic))
                    using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                        g.DrawString("No appointments in this date range.", f, Brushes.Gray, plot, sf);
                    return;
                }

                double maxVal = series.data.Max(d => d.Value);
                double step = NiceStep(maxVal / 5);
                double axisMax = Math.Ceiling(maxVal * 1.1 / step) * step;

                // Grid lines + Y tick labels
                using (var gridPen = new Pen(Color.FromArgb(226, 232, 240), 1))
                using (var tickFont = new Font("Segoe UI", 7.5F))
                using (var tickBrush = new SolidBrush(Color.FromArgb(100, 116, 139)))
                using (var right = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
                {
                    for (double v = 0; v <= axisMax + step / 2; v += step)
                    {
                        float yy = (float)(plot.Bottom - v / axisMax * plot.Height);
                        g.DrawLine(gridPen, plot.Left, yy, plot.Right, yy);
                        g.DrawString(FormatValue(v, series.money, compact: true), tickFont, tickBrush,
                            new RectangleF(plot.Left - 50, yy - 8, 44, 16), right);
                    }
                }

                // Bars
                int n = series.data.Count;
                float slot = (float)plot.Width / n;
                float barW = Math.Min(56f, slot * 0.62f);

                using (var valFont = new Font("Segoe UI", 8F, FontStyle.Bold))
                using (var lblFont = new Font("Segoe UI", 7.5F))
                using (var darkBrush = new SolidBrush(Slate))
                using (var centerTop = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near, Trimming = StringTrimming.EllipsisWord })
                using (var centerBottom = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Far })
                {
                    for (int i = 0; i < n; i++)
                    {
                        double value = series.data[i].Value;
                        float barH = (float)(value / axisMax * chartPlotHeight);
                        float barX = plot.Left + i * slot + (slot - barW) / 2;
                        float barY = plot.Bottom - barH;
                        Color c = BarColors[i % BarColors.Length];

                        if (barH >= 1)
                        {
                            var barRect = new RectangleF(barX, barY, barW, barH);
                            using (var shadow = new SolidBrush(Color.FromArgb(25, 0, 0, 0)))
                                g.FillRectangle(shadow, barX + 3, barY + 3, barW, barH - 3);
                            using (var grad = new LinearGradientBrush(barRect, ControlPaint.Light(c, 0.35f), c, LinearGradientMode.Vertical))
                                g.FillRectangle(grad, barRect);
                            using (var edge = new Pen(ControlPaint.Dark(c, 0.05f), 1))
                                g.DrawRectangle(edge, barX, barY, barW, barH);
                        }

                        g.DrawString(FormatValue(value, series.money, compact: false), valFont, darkBrush,
                            new RectangleF(barX - 20, barY - 20, barW + 40, 18), centerBottom);

                        g.DrawString(series.data[i].Key, lblFont, darkBrush,
                            new RectangleF(plot.Left + i * slot + 2, plot.Bottom + 4, slot - 4, 30), centerTop);
                    }
                }

                // Axes
                using (var axisPen = new Pen(Color.FromArgb(100, 116, 139), 1.5f))
                {
                    g.DrawLine(axisPen, plot.Left, plot.Top - 4, plot.Left, plot.Bottom);
                    g.DrawLine(axisPen, plot.Left, plot.Bottom, plot.Right, plot.Bottom);
                }

                // Axis titles
                using (var axFont = new Font("Segoe UI", 8F, FontStyle.Bold))
                using (var axBrush = new SolidBrush(Color.FromArgb(100, 116, 139)))
                using (var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString(series.xAxis, axFont, axBrush,
                        new RectangleF(plot.Left, plot.Bottom + 35, plot.Width, 18), center);

                    GraphicsState state = g.Save();
                    g.TranslateTransform(14, plot.Top + plot.Height / 2f);
                    g.RotateTransform(-90);
                    g.DrawString(series.yAxis, axFont, axBrush, new RectangleF(-plot.Height / 2f, -9, plot.Height, 18), center);
                    g.Restore(state);
                }
            }
            catch (Exception ex)
            {
                using (var f = new Font("Segoe UI", 8F))
                    g.DrawString("Chart unavailable: " + DatabaseHelper.FriendlyMessage(ex), f, Brushes.DarkRed, 10, 10);
            }
        }

        private static double NiceStep(double raw)
        {
            if (raw <= 0) return 1;
            double mag = Math.Pow(10, Math.Floor(Math.Log10(raw)));
            double norm = raw / mag;
            double nice = norm <= 1 ? 1 : norm <= 2 ? 2 : norm <= 2.5 ? 2.5 : norm <= 5 ? 5 : 10;
            return Math.Max(1, nice * mag);
        }

        private static string FormatValue(double v, bool money, bool compact)
        {
            if (!money) return v.ToString("N0");
            if (compact && v >= 1000) return (v / 1000).ToString("0.#") + "k";
            return v.ToString("N0") + (compact ? "" : " EGP");
        }

        private void cmbReportType_SelectedIndexChanged(object sender, EventArgs e) => pnlChartCanvas.Invalidate();

        private async void btnGenerateReport_Click(object sender, EventArgs e) => await LoadReportsAsync();

        // Revisit from the sidebar: same as Generate Report, with the dates already chosen.
        async void IModuleScreen.RefreshData() => await LoadReportsAsync();

        private async void btnExport_Click(object sender, EventArgs e)
        {
            if (_report == null)
            {
                MessageBox.Show("Generate a report first.", "Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using (var dlg = new SaveFileDialog
            {
                Title = "Export Clinic Report",
                Filter = "CSV file (*.csv)|*.csv",
                FileName = $"MUST_Clinic_Report_{_reportFrom:yyyyMMdd}_{_reportTo:yyyyMMdd}.csv"
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                string csv = BuildCsv(_report, _reportFrom, _reportTo);
                try
                {
                    await Task.Run(() => File.WriteAllText(dlg.FileName, csv, new UTF8Encoding(true)));
                    MessageBox.Show("Report exported to:\n" + dlg.FileName, "Export Complete",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    MessageBox.Show("Could not write the file:\n" + ex.Message,
                        "Export Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private static string Csv(string s) => "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";

        private static string BuildCsv(ClinicReport r, DateTime from, DateTime to)
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.AppendLine("MUST Clinic - Doctor Appointment System Report");
            sb.AppendLine($"Period,{from:yyyy-MM-dd},{to:yyyy-MM-dd}");
            sb.AppendLine($"Total Appointments,{r.Summary.TotalAppointments}");
            sb.AppendLine($"Completed,{r.Summary.Completed}");
            sb.AppendLine($"Cancelled,{r.Summary.Cancelled}");
            sb.AppendLine($"Estimated Revenue (EGP),{r.Summary.RevenueEgp.ToString("0.00", inv)}");
            sb.AppendLine();
            sb.AppendLine("Doctor,Specialty,Appointments,Completed,Cancelled,Revenue (EGP)");
            foreach (DoctorReportRow d in r.Doctors)
                sb.AppendLine(string.Join(",", Csv(d.DoctorName), Csv(d.Specialty), d.Appointments,
                    d.Completed, d.Cancelled, d.RevenueEgp.ToString("0.00", inv)));
            return sb.ToString();
        }

        // ── Explicit SqlException Handler ─────────────────────────────────────
        private void HandleSqlException(SqlException ex, string operation)
        {
            switch (ex.Number)
            {
                case 2:
                case -1:
                case 53:
                case 4060:
                    MessageBox.Show("Unable to connect to SQL Server LocalDB. Please ensure LocalDB is running.",
                        "Connection Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    break;
                default:
                    MessageBox.Show($"{operation} failed: " + ex.Message,
                        "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    break;
            }
        }
    }
}
