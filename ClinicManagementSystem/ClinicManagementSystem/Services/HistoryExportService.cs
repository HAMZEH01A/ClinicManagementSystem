using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ClinicManagementSystem.Database;
using ClinicManagementSystem.Models;
using Microsoft.Data.SqlClient;

namespace ClinicManagementSystem.Services
{
    /// <summary>One appointment of the full history, with the values calculated for the export.</summary>
    public sealed class HistoryRow
    {
        public int AppointmentId;
        public DateTime Date;
        public string TimeSlot, Status, Patient, Gender, Doctor, Specialty;
        public int? TicketNumber;
        public DateTime DateOfBirth;
        public decimal Fee;

        // Calculated per row (in parallel; each row is touched by exactly one thread, so no lock is needed here)
        public int AgeAtVisit;
        public decimal Charged;
    }

    /// <summary>Totals over the whole history, built by several threads at once (see ComputeTotals).</summary>
    public sealed class HistoryTotals
    {
        public readonly Dictionary<string, int> CountByStatus = new Dictionary<string, int>();
        public readonly Dictionary<string, decimal> RevenueByDoctor = new Dictionary<string, decimal>();
        public int Rows;
        public decimal Revenue;
    }

    /// <summary>
    /// "Export full appointment history": a long-running background job with real progress and cancellation.
    ///   1. LoadAsync           async ADO.NET (OpenAsync / ExecuteReaderAsync / ReadAsync)
    ///   2. ComputeTotals       Parallel.ForEach over the rows; shared totals protected by lock
    ///   3. WriteCsvAsync       Task.Run: writes the CSV row by row, checks the token every row and reports
    ///                          the number of rows written through IProgress&lt;int&gt;
    /// </summary>
    public static class HistoryExportService
    {
        /// <summary>
        /// Demo pacing. The clinic's sample data is small (tens of rows), so without a pause the export would
        /// finish before the progress bar could be seen or Cancel pressed. Each row therefore waits a little,
        /// spreading the job over about this long in total. Progress still comes only from rows really
        /// written; with a large history the per-row pause drops to 0. Set to 0 to export at full speed.
        /// </summary>
        public static readonly TimeSpan DemoTargetDuration = TimeSpan.FromSeconds(6);
        private const int MaxPauseMs = 300;

        // ── 1. Load (async ADO.NET) ───────────────────────────────────────────
        public static async Task<List<HistoryRow>> LoadAsync(CancellationToken ct)
        {
            const string sql = @"
                SELECT a.AppointmentId, a.AppointmentDate, a.TimeSlot, a.Status, a.TicketNumber,
                       p.FullName AS Patient, p.Gender, p.DateOfBirth,
                       d.FullName AS Doctor, d.Specialty, d.ConsultationFee
                FROM   Appointments a
                JOIN   Patients p ON p.PatientId = a.PatientId
                JOIN   Doctors  d ON d.DoctorId  = a.DoctorId
                ORDER  BY a.AppointmentDate, a.AppointmentId;";

            var rows = new List<HistoryRow>();
            using (var conn = new SqlConnection(DatabaseHelper.ConnectionString))
            {
                await conn.OpenAsync(ct).ConfigureAwait(false);
                using (var cmd = new SqlCommand(sql, conn))
                using (SqlDataReader r = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                {
                    while (await r.ReadAsync(ct).ConfigureAwait(false))
                    {
                        rows.Add(new HistoryRow
                        {
                            AppointmentId = r.GetInt32(0),
                            Date = r.GetDateTime(1),
                            TimeSlot = r.GetString(2),
                            Status = r.GetString(3),
                            TicketNumber = r.IsDBNull(4) ? (int?)null : r.GetInt32(4),
                            Patient = r.GetString(5),
                            Gender = r.GetString(6),
                            DateOfBirth = r.GetDateTime(7),
                            Doctor = r.GetString(8),
                            Specialty = r.GetString(9),
                            Fee = r.GetDecimal(10)
                        });
                    }
                }
            }
            return rows;
        }

        // ── 2. Totals in parallel (shared result + lock) ──────────────────────
        /// <summary>
        /// Processes the rows on several thread-pool threads at once (Parallel.ForEach). Every thread adds to
        /// the SAME totals object. "count++" or "dict[key] += x" is really read → add → write; without the lock
        /// two threads can read the same old value and both write old+1, so one update is lost (a race
        /// condition), and a Dictionary being resized by two threads at once can even be corrupted. The lock
        /// lets only one thread at a time update the totals, so the result always equals a direct SQL count.
        /// </summary>
        public static HistoryTotals ComputeTotals(IReadOnlyList<HistoryRow> rows, CancellationToken ct)
        {
            var totals = new HistoryTotals();
            object totalsLock = new object();
            var options = new ParallelOptions { CancellationToken = ct, MaxDegreeOfParallelism = Environment.ProcessorCount };

            Parallel.ForEach(rows, options, row =>
            {
                // Per-row work: only this thread touches this row, so it needs no lock.
                row.AgeAtVisit = AgeAt(row.DateOfBirth, row.Date);
                row.Charged = row.Status == Appointment.StatusCompleted ? row.Fee : 0m;

                lock (totalsLock)   // shared result: one thread at a time
                {
                    totals.Rows++;
                    totals.CountByStatus.TryGetValue(row.Status, out int n);
                    totals.CountByStatus[row.Status] = n + 1;
                    totals.RevenueByDoctor.TryGetValue(row.Doctor, out decimal rev);
                    totals.RevenueByDoctor[row.Doctor] = rev + row.Charged;
                    totals.Revenue += row.Charged;
                }
            });
            return totals;
        }

        private static int AgeAt(DateTime dob, DateTime on)
        {
            int age = on.Year - dob.Year;
            if (on < dob.AddYears(age)) age--;
            return Math.Max(0, age);
        }

        // ── 3. Write the CSV row by row (background) ──────────────────────────
        /// <summary>
        /// Writes the file on a thread-pool thread. Before each row: ThrowIfCancellationRequested. After each
        /// row: progress.Report(rows written). Cancellation or a write error propagates to the caller, which
        /// deletes the partial file. The writer is closed (using) before the exception leaves this method.
        /// </summary>
        public static Task WriteCsvAsync(string path, IReadOnlyList<HistoryRow> rows, HistoryTotals totals,
                                         IProgress<int> progress, CancellationToken ct)
        {
            int pauseMs = rows.Count == 0 ? 0
                : Math.Min(MaxPauseMs, (int)(DemoTargetDuration.TotalMilliseconds / rows.Count));

            return Task.Run(async () =>
            {
                var inv = CultureInfo.InvariantCulture;
                using (var writer = new StreamWriter(path, false, new UTF8Encoding(true)))
                {
                    await writer.WriteLineAsync("MUST Clinic - Full Appointment History").ConfigureAwait(false);
                    await writer.WriteLineAsync($"Exported,{DateTime.Now:yyyy-MM-dd HH:mm}").ConfigureAwait(false);
                    await writer.WriteLineAsync().ConfigureAwait(false);
                    await writer.WriteLineAsync("Code,Date,Day,Time,Status,Ticket,Patient,Gender,Age at visit,Doctor,Specialty,Fee (EGP),Charged (EGP)").ConfigureAwait(false);

                    for (int i = 0; i < rows.Count; i++)
                    {
                        ct.ThrowIfCancellationRequested();
                        HistoryRow r = rows[i];
                        string line = string.Join(",",
                            $"APT-{r.AppointmentId:000}", r.Date.ToString("yyyy-MM-dd", inv), r.Date.ToString("dddd", inv),
                            Csv(r.TimeSlot), Csv(r.Status), r.TicketNumber.HasValue ? $"#{r.TicketNumber:00}" : "",
                            Csv(r.Patient), r.Gender, r.AgeAtVisit, Csv(r.Doctor), Csv(r.Specialty),
                            r.Fee.ToString("0.00", inv), r.Charged.ToString("0.00", inv));
                        await writer.WriteLineAsync(line).ConfigureAwait(false);
                        progress?.Report(i + 1);

                        if (pauseMs > 0) await Task.Delay(pauseMs, ct).ConfigureAwait(false);   // demo pacing (see above)
                    }

                    ct.ThrowIfCancellationRequested();
                    await writer.WriteLineAsync().ConfigureAwait(false);
                    await writer.WriteLineAsync("Totals (computed in parallel)").ConfigureAwait(false);
                    await writer.WriteLineAsync($"Appointments,{totals.Rows}").ConfigureAwait(false);
                    foreach (var kv in totals.CountByStatus.OrderBy(k => k.Key))
                        await writer.WriteLineAsync($"{Csv(kv.Key)},{kv.Value}").ConfigureAwait(false);
                    await writer.WriteLineAsync($"Revenue (completed visits),{totals.Revenue.ToString("0.00", inv)}").ConfigureAwait(false);
                    foreach (var kv in totals.RevenueByDoctor.OrderByDescending(k => k.Value))
                        await writer.WriteLineAsync($"{Csv(kv.Key)},{kv.Value.ToString("0.00", inv)}").ConfigureAwait(false);
                }
            }, ct);
        }

        private static string Csv(string s) => "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";
    }
}
