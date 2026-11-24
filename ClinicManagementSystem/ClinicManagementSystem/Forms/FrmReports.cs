using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using ClinicManagementSystem.DAL;
using ClinicManagementSystem.Models;

namespace ClinicManagementSystem.Forms
{
    public partial class FrmReports : Form
    {
        private static readonly Color Slate = Color.FromArgb(30, 41, 59);
        private static readonly Color[] BarColors =
        {
            Color.FromArgb(15, 118, 110), Color.FromArgb(41, 128, 185),
            Color.FromArgb(142, 68, 173), Color.FromArgb(230, 126, 34),
            Color.FromArgb(39, 174, 96),  Color.FromArgb(192, 57, 43),
            Color.FromArgb(52, 73, 94),   Color.FromArgb(241, 196, 15)
        };

        private readonly AppointmentDAL _dal = new AppointmentDAL();
        private ClinicReport _report;
        private DateTime _reportFrom, _reportTo;
        private bool _loading = false;

        public FrmReports()
        {
            InitializeComponent();
            typeof(Panel).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)
                         ?.SetValue(pnlChartCanvas, true);
        }

        /// <summary>Redraw the chart to fit the new panel bounds whenever the window is resized/maximized.</summary>
        private void pnlChartCanvas_Resize(object sender, EventArgs e) => pnlChartCanvas.Invalidate();

        private async void FrmReports_Load(object sender, EventArgs e)
        {
            if (DesignMode) return;

            cmbReportType.SelectedIndex = 0;
            dtpFrom.Value = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(-1);
            dtpTo.Value = DateTime.Today.AddDays(7);   // include this week's upcoming bookings
            await LoadReportsAsync();
        }

        // ── Data ──────────────────────────────────────────────────────────────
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
                ClinicReport report = await _dal.GetReportAsync(from, to);
                if (IsDisposed) return;

                _report = report;
                _reportFrom = from;
                _reportTo = to;
                BindKpis(report.Summary);
                BindTable(report.Doctors);
                pnlChartCanvas.Invalidate();
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                MessageBox.Show("Could not generate report:\n" + ex.Message, "Database Error",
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

        private void BindKpis(ReportSummary s)
        {
            lblKpiApptValue.Text    = s.TotalAppointments.ToString("N0");
            lblKpiRevenueValue.Text = s.RevenueEgp.ToString("N0") + " EGP";
            lblKpiAttendValue.Text  = $"{s.Completed} / {s.Cancelled}";

            var top = SpecialtyTotals().FirstOrDefault();
            lblKpiSpecValue.Text = top.Value > 0 ? top.Key : "—";
        }

        /// <summary>One bold row per specialty (totals), followed by its doctors indented underneath.</summary>
        private void BindTable(List<DoctorReportRow> rows)
        {
            dgvReportBreakdown.Rows.Clear();
            var groups = rows.GroupBy(r => r.Specialty)
                             .OrderByDescending(g => g.Sum(r => r.Appointments));

            foreach (var g in groups)
            {
                int idx = dgvReportBreakdown.Rows.Add(
                    g.Key,
                    g.Sum(r => r.Appointments).ToString("N0"),
                    g.Sum(r => r.Completed).ToString("N0"),
                    g.Sum(r => r.RevenueEgp).ToString("N0"));
                DataGridViewRow header = dgvReportBreakdown.Rows[idx];
                header.DefaultCellStyle.Font = new Font(dgvReportBreakdown.Font, FontStyle.Bold);
                header.DefaultCellStyle.BackColor = Color.FromArgb(226, 240, 238);
                header.DefaultCellStyle.ForeColor = Slate;

                foreach (DoctorReportRow r in g.OrderByDescending(r => r.Appointments))
                {
                    dgvReportBreakdown.Rows.Add(
                        "      " + r.DoctorName,
                        r.Appointments.ToString("N0"),
                        r.Completed.ToString("N0"),
                        r.RevenueEgp.ToString("N0"));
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

        /// <summary>Chart series for the selected report type.</summary>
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
                    var s = _report?.Summary ?? new ReportSummary();
                    int open = s.TotalAppointments - s.Completed - s.Cancelled;
                    return ("Appointments by Outcome", "Appointments", "Status", false,
                        new List<KeyValuePair<string, double>>
                        {
                            new KeyValuePair<string, double>("Completed", s.Completed),
                            new KeyValuePair<string, double>("Cancelled", s.Cancelled),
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

                // Plot area sized from the panel itself: 45px reserved at the top for the title/subtitle,
                // 55px at the bottom for the X-axis line, category labels and axis title, so nothing clips.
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
                // Axis top rounded up from maxValue (+10% headroom so the tallest bar's value label stays inside the plot)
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
                        float barH = (float)(value / axisMax * chartPlotHeight);   // proportional to the panel height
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

                        // Exact value above the bar
                        g.DrawString(FormatValue(value, series.money, compact: false), valFont, darkBrush,
                            new RectangleF(barX - 20, barY - 20, barW + 40, 18), centerBottom);

                        // Category label under the axis (wraps to two lines)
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

                // Axis titles (Y rotated 90°)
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
                    g.DrawString("Chart unavailable: " + ex.Message, f, Brushes.DarkRed, 10, 10);
            }
        }

        /// <summary>Rounds a raw step up to 1, 2, 2.5 or 5 × 10^n for readable gridlines.</summary>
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

        // ── Buttons ───────────────────────────────────────────────────────────
        private void cmbReportType_SelectedIndexChanged(object sender, EventArgs e) => pnlChartCanvas.Invalidate();

        private async void btnGenerateReport_Click(object sender, EventArgs e) => await LoadReportsAsync();

        /// <summary>Exports the current report to a UTF-8 CSV file (opens in Excel).</summary>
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
                    MessageBox.Show("Could not write the file (is it open in Excel?):\n" + ex.Message,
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
    }
}
