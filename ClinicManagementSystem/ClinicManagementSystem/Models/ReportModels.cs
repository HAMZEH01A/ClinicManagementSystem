using System.Collections.Generic;

namespace ClinicManagementSystem.Models
{
    /// <summary>Headline totals for a reporting date range.</summary>
    public class ReportSummary
    {
        public int     TotalAppointments { get; set; }
        public int     Completed         { get; set; }
        public int     Cancelled         { get; set; }
        public decimal RevenueEgp        { get; set; }
        /// <summary>AVG consultation fee of completed visits; null when there are none.</summary>
        public decimal? AverageFeeEgp    { get; set; }

        /// <summary>Completed visits as a share of closed visits (completed + cancelled).</summary>
        public double AttendanceRate =>
            Completed + Cancelled == 0 ? 0 : (double)Completed / (Completed + Cancelled);
    }

    /// <summary>One row of the per-doctor breakdown table.</summary>
    public class DoctorReportRow
    {
        public string  DoctorName   { get; set; }
        public string  Specialty    { get; set; }
        public int     Appointments { get; set; }
        public int     Completed    { get; set; }
        public int     Cancelled    { get; set; }
        public decimal RevenueEgp   { get; set; }
    }

    /// <summary>Everything the Reports screen needs for one date range.</summary>
    public class ClinicReport
    {
        public ReportSummary         Summary { get; set; } = new ReportSummary();
        public List<DoctorReportRow> Doctors { get; set; } = new List<DoctorReportRow>();
    }
}
