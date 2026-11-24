using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using ClinicManagementSystem.Database;
using ClinicManagementSystem.Models;
using Microsoft.Data.Sqlite;

namespace ClinicManagementSystem.DAL
{
    /// <summary>
    /// Data Access Layer for Appointments, the live waiting queue and report statistics.
    /// All SQL is parameterized; every public method has an async wrapper that runs on the thread pool.
    /// </summary>
    public class AppointmentDAL
    {
        private const string DateFormat = "yyyy-MM-dd";

        private const string SelectJoined = @"
            SELECT a.AppointmentID, a.PatientID, a.DoctorID, a.AppointmentDate, a.TimeSlot,
                   a.Status, a.QueueNumber, a.CheckInTime, a.Notes, a.CreatedAt,
                   p.FullName AS PatientName,
                   d.FullName AS DoctorName, d.Specialty, d.ConsultationFee
            FROM   Appointments a
            JOIN   Patients p ON p.PatientID = a.PatientID
            JOIN   Doctors  d ON d.DoctorID  = a.DoctorID";

        private const string ActiveStatusList = "('Scheduled','Waiting','In Consultation')";

        // ── Search / Filter ───────────────────────────────────────────────────
        /// <summary>
        /// Filters appointments by keyword (patient, doctor or specialty), status, date and doctor.
        /// Any null argument means "no filter".
        /// </summary>
        public List<Appointment> Search(string keyword = null, string status = null,
                                        DateTime? date = null, int? doctorId = null)
        {
            string sql = SelectJoined + @"
            WHERE  (@kw IS NULL OR p.FullName LIKE @kw OR d.FullName LIKE @kw OR d.Specialty LIKE @kw)
              AND  (@status   IS NULL OR a.Status = @status)
              AND  (@date     IS NULL OR a.AppointmentDate = @date)
              AND  (@doctorId IS NULL OR a.DoctorID = @doctorId);";
            try
            {
                DataTable dt = DatabaseHelper.GetDataTable(sql, cmd =>
                {
                    cmd.Parameters.AddWithValue("@kw",
                        string.IsNullOrWhiteSpace(keyword) ? (object)DBNull.Value : $"%{keyword.Trim()}%");
                    cmd.Parameters.AddWithValue("@status",
                        string.IsNullOrWhiteSpace(status) ? (object)DBNull.Value : status);
                    cmd.Parameters.AddWithValue("@date",
                        date.HasValue ? date.Value.ToString(DateFormat) : (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@doctorId",
                        doctorId.HasValue ? doctorId.Value : (object)DBNull.Value);
                });

                return dt.Rows.Cast<DataRow>()
                         .Select(MapRow)
                         .OrderByDescending(a => a.AppointmentDate)
                         .ThenBy(a => a.SlotTime)
                         .ToList();
            }
            catch (Exception ex)
            {
                throw new Exception("Error loading appointments: " + ex.Message, ex);
            }
        }

        public Task<List<Appointment>> SearchAsync(string keyword = null, string status = null,
                                                   DateTime? date = null, int? doctorId = null)
            => Task.Run(() => Search(keyword, status, date, doctorId));

        public Appointment GetById(int appointmentId)
        {
            try
            {
                DataTable dt = DatabaseHelper.GetDataTable(SelectJoined + " WHERE a.AppointmentID = @id;",
                    cmd => cmd.Parameters.AddWithValue("@id", appointmentId));
                return dt.Rows.Count > 0 ? MapRow(dt.Rows[0]) : null;
            }
            catch (Exception ex)
            {
                throw new Exception("Error fetching appointment: " + ex.Message, ex);
            }
        }

        // ── Double-booking checks ─────────────────────────────────────────────
        /// <summary>True when the doctor already has an active appointment in this date + slot.</summary>
        public bool DoctorHasConflict(int doctorId, DateTime date, string timeSlot, int excludeAppointmentId = 0)
            => CountActive("DoctorID", doctorId, date, timeSlot, excludeAppointmentId) > 0;

        /// <summary>True when the patient is already booked (with any doctor) in this date + slot.</summary>
        public bool PatientHasConflict(int patientId, DateTime date, string timeSlot, int excludeAppointmentId = 0)
            => CountActive("PatientID", patientId, date, timeSlot, excludeAppointmentId) > 0;

        public Task<bool> DoctorHasConflictAsync(int doctorId, DateTime date, string timeSlot, int excludeId = 0)
            => Task.Run(() => DoctorHasConflict(doctorId, date, timeSlot, excludeId));

        public Task<bool> PatientHasConflictAsync(int patientId, DateTime date, string timeSlot, int excludeId = 0)
            => Task.Run(() => PatientHasConflict(patientId, date, timeSlot, excludeId));

        private int CountActive(string column, int id, DateTime date, string timeSlot, int excludeId)
        {
            // column is one of two compile-time constants above, never user input.
            string sql = $@"SELECT COUNT(1) FROM Appointments
                            WHERE {column} = @id AND AppointmentDate = @date AND TimeSlot = @slot
                              AND Status IN {ActiveStatusList} AND AppointmentID <> @exclude;";
            try
            {
                object result = DatabaseHelper.ExecuteScalar(sql, cmd =>
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.Parameters.AddWithValue("@date", date.ToString(DateFormat));
                    cmd.Parameters.AddWithValue("@slot", timeSlot ?? "");
                    cmd.Parameters.AddWithValue("@exclude", excludeId);
                });
                return Convert.ToInt32(result);
            }
            catch (Exception ex)
            {
                throw new Exception("Error checking availability: " + ex.Message, ex);
            }
        }

        // ── Insert ────────────────────────────────────────────────────────────
        /// <summary>
        /// Books an appointment. The INSERT re-checks the doctor's slot in the same statement, so two
        /// simultaneous bookings cannot both succeed. Returns the new ID, or 0 if the slot was taken.
        /// </summary>
        public int Insert(Appointment appt)
        {
            string sql = $@"
                INSERT INTO Appointments (PatientID, DoctorID, AppointmentDate, TimeSlot, Status, QueueNumber, CheckInTime, Notes)
                SELECT @p, @d, @date, @slot, @status,
                       CASE WHEN @status IN ('Waiting','In Consultation')
                            THEN (SELECT COALESCE(MAX(QueueNumber), 0) + 1 FROM Appointments WHERE AppointmentDate = @date)
                       END,
                       CASE WHEN @status IN ('Waiting','In Consultation') THEN @now END,
                       @notes
                WHERE  NOT EXISTS (SELECT 1 FROM Appointments
                                   WHERE DoctorID = @d AND AppointmentDate = @date AND TimeSlot = @slot
                                     AND Status IN {ActiveStatusList})
                   OR  @status NOT IN {ActiveStatusList};
                SELECT CASE WHEN changes() > 0 THEN last_insert_rowid() ELSE 0 END;";
            try
            {
                object result = DatabaseHelper.ExecuteScalar(sql, cmd => AddWriteParams(cmd, appt));
                return Convert.ToInt32(result);
            }
            catch (Exception ex)
            {
                throw new Exception("Error booking appointment: " + ex.Message, ex);
            }
        }

        public Task<int> InsertAsync(Appointment appt) => Task.Run(() => Insert(appt));

        // ── Update / Reschedule ───────────────────────────────────────────────
        /// <summary>
        /// Updates patient, doctor, date, slot, status and notes. Moving back to Scheduled clears the
        /// queue ticket; moving to Waiting/In Consultation assigns one if the patient has none yet.
        /// Returns false if the new slot is already taken by another active appointment.
        /// </summary>
        public bool Update(Appointment appt)
        {
            string sql = $@"
                UPDATE Appointments SET
                    PatientID       = @p,
                    DoctorID        = @d,
                    AppointmentDate = @date,
                    TimeSlot        = @slot,
                    Status          = @status,
                    QueueNumber     = CASE
                        WHEN @status = 'Scheduled' THEN NULL
                        WHEN @status IN ('Waiting','In Consultation') AND QueueNumber IS NULL
                            THEN (SELECT COALESCE(MAX(QueueNumber), 0) + 1 FROM Appointments WHERE AppointmentDate = @date)
                        ELSE QueueNumber END,
                    CheckInTime     = CASE
                        WHEN @status = 'Scheduled' THEN NULL
                        WHEN @status IN ('Waiting','In Consultation') AND CheckInTime IS NULL THEN @now
                        ELSE CheckInTime END,
                    Notes           = @notes
                WHERE AppointmentID = @id
                  AND (@status NOT IN {ActiveStatusList}
                       OR NOT EXISTS (SELECT 1 FROM Appointments
                                      WHERE DoctorID = @d AND AppointmentDate = @date AND TimeSlot = @slot
                                        AND Status IN {ActiveStatusList} AND AppointmentID <> @id));";
            try
            {
                int rows = DatabaseHelper.ExecuteNonQuery(sql, cmd =>
                {
                    AddWriteParams(cmd, appt);
                    cmd.Parameters.AddWithValue("@id", appt.AppointmentID);
                });
                return rows > 0;
            }
            catch (Exception ex)
            {
                throw new Exception("Error updating appointment: " + ex.Message, ex);
            }
        }

        public Task<bool> UpdateAsync(Appointment appt) => Task.Run(() => Update(appt));

        private static void AddWriteParams(SqliteCommand cmd, Appointment appt)
        {
            cmd.Parameters.AddWithValue("@p", appt.PatientID);
            cmd.Parameters.AddWithValue("@d", appt.DoctorID);
            cmd.Parameters.AddWithValue("@date", appt.AppointmentDate.ToString(DateFormat));
            cmd.Parameters.AddWithValue("@slot", appt.TimeSlot ?? "");
            cmd.Parameters.AddWithValue("@status", appt.Status ?? Appointment.StatusScheduled);
            cmd.Parameters.AddWithValue("@now", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            cmd.Parameters.AddWithValue("@notes",
                string.IsNullOrWhiteSpace(appt.Notes) ? (object)DBNull.Value : appt.Notes.Trim());
        }

        // ── Status transitions ────────────────────────────────────────────────
        /// <summary>
        /// Moves an appointment from <paramref name="fromStatus"/> to <paramref name="toStatus"/>.
        /// Returns false if the record was no longer in <paramref name="fromStatus"/> (stale screen).
        /// </summary>
        public bool ChangeStatus(int appointmentId, string fromStatus, string toStatus)
        {
            string sql = @"UPDATE Appointments SET Status = @to
                           WHERE AppointmentID = @id AND Status = @from;";
            try
            {
                return DatabaseHelper.ExecuteNonQuery(sql, cmd =>
                {
                    cmd.Parameters.AddWithValue("@to", toStatus);
                    cmd.Parameters.AddWithValue("@from", fromStatus);
                    cmd.Parameters.AddWithValue("@id", appointmentId);
                }) > 0;
            }
            catch (Exception ex)
            {
                throw new Exception("Error updating appointment status: " + ex.Message, ex);
            }
        }

        public Task<bool> ChangeStatusAsync(int appointmentId, string fromStatus, string toStatus)
            => Task.Run(() => ChangeStatus(appointmentId, fromStatus, toStatus));

        /// <summary>Cancels any not-yet-finished appointment.</summary>
        public bool Cancel(int appointmentId)
        {
            string sql = $@"UPDATE Appointments SET Status = 'Cancelled'
                            WHERE AppointmentID = @id AND Status IN {ActiveStatusList};";
            try
            {
                return DatabaseHelper.ExecuteNonQuery(sql,
                    cmd => cmd.Parameters.AddWithValue("@id", appointmentId)) > 0;
            }
            catch (Exception ex)
            {
                throw new Exception("Error cancelling appointment: " + ex.Message, ex);
            }
        }

        public Task<bool> CancelAsync(int appointmentId) => Task.Run(() => Cancel(appointmentId));

        /// <summary>Permanently deletes an appointment, but only if it is Cancelled.</summary>
        public bool DeleteCancelled(int appointmentId)
        {
            try
            {
                return DatabaseHelper.ExecuteNonQuery(
                    "DELETE FROM Appointments WHERE AppointmentID = @id AND Status = 'Cancelled';",
                    cmd => cmd.Parameters.AddWithValue("@id", appointmentId)) > 0;
            }
            catch (Exception ex)
            {
                throw new Exception("Error deleting appointment: " + ex.Message, ex);
            }
        }

        public Task<bool> DeleteCancelledAsync(int appointmentId) => Task.Run(() => DeleteCancelled(appointmentId));

        // ── Waiting Queue ─────────────────────────────────────────────────────
        /// <summary>
        /// Today's open appointments, ordered: In Consultation, then Waiting by ticket, then Scheduled by slot.
        /// </summary>
        public List<Appointment> GetTodayQueue()
        {
            string sql = SelectJoined + $@"
                WHERE a.AppointmentDate = @today AND a.Status IN {ActiveStatusList};";
            try
            {
                DataTable dt = DatabaseHelper.GetDataTable(sql,
                    cmd => cmd.Parameters.AddWithValue("@today", DateTime.Today.ToString(DateFormat)));

                return dt.Rows.Cast<DataRow>()
                         .Select(MapRow)
                         .OrderBy(a => a.Status == Appointment.StatusInConsultation ? 0
                                     : a.Status == Appointment.StatusWaiting ? 1 : 2)
                         .ThenBy(a => a.QueueNumber ?? int.MaxValue)
                         .ThenBy(a => a.SlotTime)
                         .ToList();
            }
            catch (Exception ex)
            {
                throw new Exception("Error loading today's queue: " + ex.Message, ex);
            }
        }

        public Task<List<Appointment>> GetTodayQueueAsync() => Task.Run(() => GetTodayQueue());

        /// <summary>Number of appointments completed today.</summary>
        public int GetCompletedTodayCount()
        {
            try
            {
                object r = DatabaseHelper.ExecuteScalar(
                    "SELECT COUNT(1) FROM Appointments WHERE AppointmentDate = @today AND Status = 'Completed';",
                    cmd => cmd.Parameters.AddWithValue("@today", DateTime.Today.ToString(DateFormat)));
                return Convert.ToInt32(r);
            }
            catch (Exception ex)
            {
                throw new Exception("Error counting completed visits: " + ex.Message, ex);
            }
        }

        public Task<int> GetCompletedTodayCountAsync() => Task.Run(() => GetCompletedTodayCount());

        /// <summary>
        /// Check-in: Scheduled -> Waiting, assigning the next sequential ticket number for that day.
        /// The number is computed inside the UPDATE so two receptionists can never get the same ticket.
        /// </summary>
        public bool CheckIn(int appointmentId)
        {
            string sql = @"
                UPDATE Appointments SET
                    Status      = 'Waiting',
                    QueueNumber = COALESCE(QueueNumber,
                                  (SELECT COALESCE(MAX(q.QueueNumber), 0) + 1 FROM Appointments q
                                   WHERE q.AppointmentDate = Appointments.AppointmentDate)),
                    CheckInTime = COALESCE(CheckInTime, @now)
                WHERE AppointmentID = @id AND Status = 'Scheduled';";
            try
            {
                return DatabaseHelper.ExecuteNonQuery(sql, cmd =>
                {
                    cmd.Parameters.AddWithValue("@id", appointmentId);
                    cmd.Parameters.AddWithValue("@now", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                }) > 0;
            }
            catch (Exception ex)
            {
                throw new Exception("Error checking in patient: " + ex.Message, ex);
            }
        }

        public Task<bool> CheckInAsync(int appointmentId) => Task.Run(() => CheckIn(appointmentId));

        // ── Reports ───────────────────────────────────────────────────────────
        /// <summary>
        /// Totals and per-doctor breakdown for appointments dated between from and to (inclusive).
        /// Revenue is estimated as the doctor's consultation fee for each Completed visit.
        /// </summary>
        public ClinicReport GetReport(DateTime from, DateTime to)
        {
            var report = new ClinicReport();
            string sql = @"
                SELECT d.FullName AS DoctorName, d.Specialty,
                       COUNT(a.AppointmentID)                                         AS Total,
                       SUM(CASE WHEN a.Status = 'Completed' THEN 1 ELSE 0 END)        AS Completed,
                       SUM(CASE WHEN a.Status = 'Cancelled' THEN 1 ELSE 0 END)        AS Cancelled,
                       SUM(CASE WHEN a.Status = 'Completed' THEN d.ConsultationFee ELSE 0 END) AS Revenue
                FROM   Appointments a
                JOIN   Doctors d ON d.DoctorID = a.DoctorID
                WHERE  a.AppointmentDate BETWEEN @from AND @to
                GROUP  BY d.DoctorID, d.FullName, d.Specialty
                ORDER  BY Total DESC, d.FullName;";
            try
            {
                DataTable dt = DatabaseHelper.GetDataTable(sql, cmd =>
                {
                    cmd.Parameters.AddWithValue("@from", from.Date.ToString(DateFormat));
                    cmd.Parameters.AddWithValue("@to", to.Date.ToString(DateFormat));
                });

                foreach (DataRow row in dt.Rows)
                {
                    report.Doctors.Add(new DoctorReportRow
                    {
                        DoctorName   = row["DoctorName"].ToString(),
                        Specialty    = row["Specialty"].ToString(),
                        Appointments = ToInt(row["Total"]),
                        Completed    = ToInt(row["Completed"]),
                        Cancelled    = ToInt(row["Cancelled"]),
                        RevenueEgp   = ToDecimal(row["Revenue"])
                    });
                }

                report.Summary = new ReportSummary
                {
                    TotalAppointments = report.Doctors.Sum(r => r.Appointments),
                    Completed         = report.Doctors.Sum(r => r.Completed),
                    Cancelled         = report.Doctors.Sum(r => r.Cancelled),
                    RevenueEgp        = report.Doctors.Sum(r => r.RevenueEgp)
                };
                return report;
            }
            catch (Exception ex)
            {
                throw new Exception("Error generating report: " + ex.Message, ex);
            }
        }

        public Task<ClinicReport> GetReportAsync(DateTime from, DateTime to) => Task.Run(() => GetReport(from, to));

        // ── Mapping helpers ───────────────────────────────────────────────────
        private static int ToInt(object v) => v == null || v == DBNull.Value ? 0 : Convert.ToInt32(v);
        private static decimal ToDecimal(object v) => v == null || v == DBNull.Value ? 0m : Convert.ToDecimal(v);

        private static Appointment MapRow(DataRow row)
        {
            DateTime? checkIn = null;
            if (row["CheckInTime"] != DBNull.Value &&
                DateTime.TryParse(row["CheckInTime"].ToString(), CultureInfo.InvariantCulture,
                                  DateTimeStyles.None, out DateTime ci))
                checkIn = ci;

            return new Appointment
            {
                AppointmentID   = Convert.ToInt32(row["AppointmentID"]),
                PatientID       = Convert.ToInt32(row["PatientID"]),
                DoctorID        = Convert.ToInt32(row["DoctorID"]),
                AppointmentDate = DateTime.ParseExact(row["AppointmentDate"].ToString(), DateFormat, CultureInfo.InvariantCulture),
                TimeSlot        = row["TimeSlot"].ToString(),
                Status          = row["Status"].ToString(),
                QueueNumber     = row["QueueNumber"] == DBNull.Value ? (int?)null : Convert.ToInt32(row["QueueNumber"]),
                CheckInTime     = checkIn,
                Notes           = row["Notes"] == DBNull.Value ? null : row["Notes"].ToString(),
                CreatedAt       = Convert.ToDateTime(row["CreatedAt"], CultureInfo.InvariantCulture),
                PatientName     = row["PatientName"].ToString(),
                DoctorName      = row["DoctorName"].ToString(),
                Specialty       = row["Specialty"].ToString(),
                ConsultationFee = ToDecimal(row["ConsultationFee"])
            };
        }
    }
}
