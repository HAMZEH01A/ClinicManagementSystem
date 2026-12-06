using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using ClinicManagementSystem.Database;
using ClinicManagementSystem.Models;
using Microsoft.Data.SqlClient;

namespace ClinicManagementSystem.DAL
{
    /// <summary>
    /// Data Access Layer for Appointments, the live waiting queue, report statistics,
    /// and transactional booking with ClinicAuditLog entries.
    /// Uses SqlDataAdapter (disconnected) for reads, SqlCommand (connected) for writes,
    /// and SqlTransaction (BeginTransaction, Commit, Rollback) for multi-step operations.
    /// </summary>
    public class AppointmentDAL
    {
        private const string DateFormat = "yyyy-MM-dd";

        private const string SelectJoined = @"
            SELECT a.AppointmentId, a.PatientId, a.DoctorId, a.AppointmentDate, a.TimeSlot,
                   a.Status, a.TicketNumber, a.Notes, a.CreatedAt,
                   (SELECT MAX(l.LoggedAt) FROM ClinicAuditLog l
                    WHERE  l.AppointmentId = a.AppointmentId
                      AND  l.ActionTaken LIKE N'%→ Waiting') AS CheckInTime,
                   p.FullName AS PatientName,
                   d.FullName AS DoctorName, d.Specialty, d.ConsultationFee
            FROM   Appointments a
            JOIN   Patients p ON p.PatientId = a.PatientId
            JOIN   Doctors  d ON d.DoctorId  = a.DoctorId";

        private const string ActiveStatusList = "('Scheduled','Waiting','In Consultation')";

        // ── Search / Filter (SqlDataAdapter + DataTable – Disconnected) ───────
        public List<Appointment> Search(string keyword = null, string status = null,
                                        DateTime? date = null, int? doctorId = null)
        {
            string sql = SelectJoined + @"
            WHERE  (@kw IS NULL OR p.FullName LIKE @kw OR d.FullName LIKE @kw OR d.Specialty LIKE @kw)
              AND  (@status   IS NULL OR a.Status = @status)
              AND  (@date     IS NULL OR a.AppointmentDate = @date)
              AND  (@doctorId IS NULL OR a.DoctorId = @doctorId);";
            try
            {
                using (var conn = new SqlConnection(DatabaseHelper.ConnectionString))
                {
                    conn.Open();
                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.Add("@kw", SqlDbType.NVarChar, 200).Value =
                            string.IsNullOrWhiteSpace(keyword) ? (object)DBNull.Value : $"%{keyword.Trim()}%";
                        cmd.Parameters.Add("@status", SqlDbType.NVarChar, 20).Value =
                            string.IsNullOrWhiteSpace(status) ? (object)DBNull.Value : status;
                        cmd.Parameters.Add("@date", SqlDbType.Date).Value =
                            date.HasValue ? (object)date.Value.Date : DBNull.Value;
                        cmd.Parameters.Add("@doctorId", SqlDbType.Int).Value =
                            doctorId.HasValue ? (object)doctorId.Value : DBNull.Value;

                        using (var adapter = new SqlDataAdapter(cmd))
                        {
                            DataTable dt = new DataTable();
                            adapter.Fill(dt);

                            return dt.Rows.Cast<DataRow>()
                                     .Select(MapRow)
                                     .OrderByDescending(a => a.AppointmentDate)
                                     .ThenBy(a => a.SlotTime)
                                     .ToList();
                        }
                    }
                }
            }
            catch (SqlException ex)
            {
                throw new Exception(DatabaseHelper.TranslateSqlException(ex), ex);
            }
        }

        public Task<List<Appointment>> SearchAsync(string keyword = null, string status = null,
                                                   DateTime? date = null, int? doctorId = null)
            => Task.Run(() => Search(keyword, status, date, doctorId));

        public Appointment GetById(int appointmentId)
        {
            try
            {
                DataTable dt = DatabaseHelper.GetDataTable(SelectJoined + " WHERE a.AppointmentId = @id;",
                    cmd => cmd.Parameters.Add("@id", SqlDbType.Int).Value = appointmentId);
                return dt.Rows.Count > 0 ? MapRow(dt.Rows[0]) : null;
            }
            catch (SqlException ex)
            {
                throw new Exception(DatabaseHelper.TranslateSqlException(ex), ex);
            }
        }

        // ── Double-booking checks (ExecuteScalar – Connected) ─────────────────
        public bool DoctorHasConflict(int doctorId, DateTime date, string timeSlot, int excludeAppointmentId = 0)
            => CountActive("DoctorId", doctorId, date, timeSlot, excludeAppointmentId) > 0;

        public bool PatientHasConflict(int patientId, DateTime date, string timeSlot, int excludeAppointmentId = 0)
            => CountActive("PatientId", patientId, date, timeSlot, excludeAppointmentId) > 0;

        public Task<bool> DoctorHasConflictAsync(int doctorId, DateTime date, string timeSlot, int excludeId = 0)
            => Task.Run(() => DoctorHasConflict(doctorId, date, timeSlot, excludeId));

        public Task<bool> PatientHasConflictAsync(int patientId, DateTime date, string timeSlot, int excludeId = 0)
            => Task.Run(() => PatientHasConflict(patientId, date, timeSlot, excludeId));

        private int CountActive(string column, int id, DateTime date, string timeSlot, int excludeId)
        {
            // column is one of two compile-time constants, never user input.
            string sql = $@"SELECT COUNT(1) FROM Appointments
                            WHERE {column} = @id AND AppointmentDate = @date AND TimeSlot = @slot
                              AND Status IN {ActiveStatusList} AND AppointmentId <> @exclude;";
            try
            {
                object result = DatabaseHelper.ExecuteScalar(sql, cmd =>
                {
                    cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;
                    cmd.Parameters.Add("@date", SqlDbType.Date).Value = date.Date;
                    cmd.Parameters.Add("@slot", SqlDbType.NVarChar, 20).Value = timeSlot ?? "";
                    cmd.Parameters.Add("@exclude", SqlDbType.Int).Value = excludeId;
                });
                return Convert.ToInt32(result);
            }
            catch (SqlException ex)
            {
                throw new Exception(DatabaseHelper.TranslateSqlException(ex), ex);
            }
        }

        // ── Insert with Transaction (BookAppointmentWithAudit) ────────────────
        /// <summary>
        /// Books an appointment inside a SqlTransaction:
        ///   Command 1: INSERT INTO Appointments ... OUTPUT INSERTED.AppointmentId
        ///   Command 2: INSERT INTO ClinicAuditLog
        /// Calls tx.Commit() on success, tx.Rollback() on any SqlException/Exception.
        /// simulateAuditFailure (admin demo only): sends NULL into the NOT NULL column
        /// ClinicAuditLog.AppointmentId, so Command 2 fails with a real SqlException (error 515)
        /// after Command 1 succeeded, and the whole transaction is rolled back.
        /// </summary>
        public int Insert(Appointment appt, string performedBy = "System", bool simulateAuditFailure = false)
        {
            using (var conn = new SqlConnection(DatabaseHelper.ConnectionString))
            {
                conn.Open();
                using (SqlTransaction tx = conn.BeginTransaction())
                {
                    try
                    {
                        // Check for double-booking within the transaction
                        string checkSql = $@"SELECT COUNT(1) FROM Appointments
                            WHERE DoctorId = @d AND AppointmentDate = @date AND TimeSlot = @slot
                              AND Status IN {ActiveStatusList};";
                        using (var checkCmd = new SqlCommand(checkSql, conn, tx))
                        {
                            checkCmd.Parameters.Add("@d", SqlDbType.Int).Value = appt.DoctorID;
                            checkCmd.Parameters.Add("@date", SqlDbType.Date).Value = appt.AppointmentDate.Date;
                            checkCmd.Parameters.Add("@slot", SqlDbType.NVarChar, 20).Value = appt.TimeSlot ?? "";
                            int existing = Convert.ToInt32(checkCmd.ExecuteScalar());
                            if (existing > 0 && Appointment.IsActiveStatus(appt.Status))
                            {
                                tx.Rollback();
                                return 0; // slot taken
                            }
                        }

                        // Command 1: INSERT appointment
                        string insertSql = @"
                            INSERT INTO Appointments (PatientId, DoctorId, AppointmentDate, TimeSlot, Status, TicketNumber, Notes)
                            OUTPUT INSERTED.AppointmentId
                            VALUES (@p, @d, @date, @slot, @status, @ticket, @notes);";

                        int newId;
                        using (var cmd1 = new SqlCommand(insertSql, conn, tx))
                        {
                            cmd1.Parameters.Add("@p", SqlDbType.Int).Value = appt.PatientID;
                            cmd1.Parameters.Add("@d", SqlDbType.Int).Value = appt.DoctorID;
                            cmd1.Parameters.Add("@date", SqlDbType.Date).Value = appt.AppointmentDate.Date;
                            cmd1.Parameters.Add("@slot", SqlDbType.NVarChar, 20).Value = appt.TimeSlot ?? "";
                            cmd1.Parameters.Add("@status", SqlDbType.NVarChar, 20).Value = appt.Status ?? Appointment.StatusScheduled;
                            cmd1.Parameters.Add("@ticket", SqlDbType.Int).Value =
                                appt.QueueNumber.HasValue ? (object)appt.QueueNumber.Value : DBNull.Value;
                            cmd1.Parameters.Add("@notes", SqlDbType.NVarChar, 500).Value = NotesValue(appt.Notes);
                            newId = Convert.ToInt32(cmd1.ExecuteScalar());
                        }

                        // Command 2: INSERT audit log entry
                        string auditSql = @"
                            INSERT INTO ClinicAuditLog (AppointmentId, ActionTaken, PerformedBy)
                            VALUES (@appId, @action, @user);";

                        using (var cmd2 = new SqlCommand(auditSql, conn, tx))
                        {
                            // Demo: NULL violates "AppointmentId INT NOT NULL" -> real SqlException 515
                            cmd2.Parameters.Add("@appId", SqlDbType.Int).Value =
                                simulateAuditFailure ? (object)DBNull.Value : newId;
                            cmd2.Parameters.Add("@action", SqlDbType.NVarChar, 100).Value = "Appointment Booked";
                            cmd2.Parameters.Add("@user", SqlDbType.NVarChar, 50).Value = performedBy;
                            cmd2.ExecuteNonQuery();
                        }

                        tx.Commit();
                        return newId;
                    }
                    catch (SqlException ex)
                    {
                        try { tx.Rollback(); }
                        catch (Exception rbEx) { System.Diagnostics.Debug.WriteLine("[Tx] rollback skipped (connection already broken, SQL Server rolls back automatically): " + rbEx.Message); }
                        throw new Exception(DatabaseHelper.TranslateSqlException(ex), ex);
                    }
                    catch (Exception)
                    {
                        try { tx.Rollback(); }
                        catch (Exception rbEx) { System.Diagnostics.Debug.WriteLine("[Tx] rollback skipped (connection already broken, SQL Server rolls back automatically): " + rbEx.Message); }
                        throw;
                    }
                }
            }
        }

        public Task<int> InsertAsync(Appointment appt, string performedBy = "System")
            => Task.Run(() => Insert(appt, performedBy));

        // ── Update / Reschedule ───────────────────────────────────────────────
        public bool Update(Appointment appt)
        {
            string sql = $@"
                UPDATE Appointments SET
                    PatientId       = @p,
                    DoctorId        = @d,
                    AppointmentDate = @date,
                    TimeSlot        = @slot,
                    Status          = @status,
                    Notes           = @notes,
                    TicketNumber    = CASE
                        WHEN @status = 'Scheduled' THEN NULL
                        WHEN @status IN ('Waiting','In Consultation') AND TicketNumber IS NULL
                            THEN (SELECT ISNULL(MAX(TicketNumber), 0) + 1 FROM Appointments WHERE AppointmentDate = @date)
                        ELSE TicketNumber END
                WHERE AppointmentId = @id
                  AND (@status NOT IN {ActiveStatusList}
                       OR NOT EXISTS (SELECT 1 FROM Appointments
                                      WHERE DoctorId = @d AND AppointmentDate = @date AND TimeSlot = @slot
                                        AND Status IN {ActiveStatusList} AND AppointmentId <> @id));";
            try
            {
                int rows = DatabaseHelper.ExecuteNonQuery(sql, cmd =>
                {
                    cmd.Parameters.Add("@p", SqlDbType.Int).Value = appt.PatientID;
                    cmd.Parameters.Add("@d", SqlDbType.Int).Value = appt.DoctorID;
                    cmd.Parameters.Add("@date", SqlDbType.Date).Value = appt.AppointmentDate.Date;
                    cmd.Parameters.Add("@slot", SqlDbType.NVarChar, 20).Value = appt.TimeSlot ?? "";
                    cmd.Parameters.Add("@status", SqlDbType.NVarChar, 20).Value = appt.Status ?? Appointment.StatusScheduled;
                    cmd.Parameters.Add("@notes", SqlDbType.NVarChar, 500).Value = NotesValue(appt.Notes);
                    cmd.Parameters.Add("@id", SqlDbType.Int).Value = appt.AppointmentID;
                });
                return rows > 0;
            }
            catch (SqlException ex)
            {
                throw new Exception(DatabaseHelper.TranslateSqlException(ex), ex);
            }
        }

        public Task<bool> UpdateAsync(Appointment appt) => Task.Run(() => Update(appt));

        // ── Status transitions with Transaction (UpdateAppointmentStatusWithAudit) ─
        /// <summary>
        /// Changes appointment status inside a SqlTransaction:
        ///   Command 1: UPDATE Appointments SET Status = @to ...
        ///   Command 2: INSERT INTO ClinicAuditLog
        /// Commits on success, Rolls back on failure.
        /// </summary>
        public bool ChangeStatus(int appointmentId, string fromStatus, string toStatus, string performedBy = "System")
        {
            using (var conn = new SqlConnection(DatabaseHelper.ConnectionString))
            {
                conn.Open();
                using (SqlTransaction tx = conn.BeginTransaction())
                {
                    try
                    {
                        // Command 1: Update status (and assign ticket if moving to Waiting)
                        string updateSql = @"
                            UPDATE Appointments SET
                                Status       = @to,
                                TicketNumber = CASE
                                    WHEN @to IN ('Waiting','In Consultation') AND TicketNumber IS NULL
                                        THEN (SELECT ISNULL(MAX(a2.TicketNumber), 0) + 1
                                              FROM Appointments a2 WHERE a2.AppointmentDate = Appointments.AppointmentDate)
                                    WHEN @to = 'Scheduled' THEN NULL
                                    ELSE TicketNumber END
                            WHERE AppointmentId = @id AND Status = @from;";

                        int rows;
                        using (var cmd1 = new SqlCommand(updateSql, conn, tx))
                        {
                            cmd1.Parameters.Add("@to", SqlDbType.NVarChar, 20).Value = toStatus;
                            cmd1.Parameters.Add("@from", SqlDbType.NVarChar, 20).Value = fromStatus;
                            cmd1.Parameters.Add("@id", SqlDbType.Int).Value = appointmentId;
                            rows = cmd1.ExecuteNonQuery();
                        }

                        if (rows == 0)
                        {
                            tx.Rollback();
                            return false;
                        }

                        // Command 2: Audit log entry
                        string auditSql = @"
                            INSERT INTO ClinicAuditLog (AppointmentId, ActionTaken, PerformedBy)
                            VALUES (@appId, @action, @user);";

                        using (var cmd2 = new SqlCommand(auditSql, conn, tx))
                        {
                            cmd2.Parameters.Add("@appId", SqlDbType.Int).Value = appointmentId;
                            cmd2.Parameters.Add("@action", SqlDbType.NVarChar, 100).Value =
                                $"Status changed: {fromStatus} → {toStatus}";
                            cmd2.Parameters.Add("@user", SqlDbType.NVarChar, 50).Value = performedBy;
                            cmd2.ExecuteNonQuery();
                        }

                        tx.Commit();
                        return true;
                    }
                    catch (SqlException ex)
                    {
                        try { tx.Rollback(); }
                        catch (Exception rbEx) { System.Diagnostics.Debug.WriteLine("[Tx] rollback skipped (connection already broken, SQL Server rolls back automatically): " + rbEx.Message); }
                        throw new Exception(DatabaseHelper.TranslateSqlException(ex), ex);
                    }
                    catch (Exception)
                    {
                        try { tx.Rollback(); }
                        catch (Exception rbEx) { System.Diagnostics.Debug.WriteLine("[Tx] rollback skipped (connection already broken, SQL Server rolls back automatically): " + rbEx.Message); }
                        throw;
                    }
                }
            }
        }

        public Task<bool> ChangeStatusAsync(int appointmentId, string fromStatus, string toStatus, string performedBy = "System")
            => Task.Run(() => ChangeStatus(appointmentId, fromStatus, toStatus, performedBy));

        /// <summary>
        /// Cancels any not-yet-finished appointment inside a SqlTransaction:
        ///   Command 1: UPDATE Appointments SET Status = 'Cancelled' (OUTPUT the previous status)
        ///   Command 2: INSERT INTO ClinicAuditLog
        /// </summary>
        public bool Cancel(int appointmentId, string performedBy = "System")
        {
            using (var conn = new SqlConnection(DatabaseHelper.ConnectionString))
            {
                conn.Open();
                using (SqlTransaction tx = conn.BeginTransaction())
                {
                    try
                    {
                        string previousStatus;
                        using (var cmd1 = new SqlCommand($@"
                            UPDATE Appointments SET Status = 'Cancelled'
                            OUTPUT DELETED.Status
                            WHERE AppointmentId = @id AND Status IN {ActiveStatusList};", conn, tx))
                        {
                            cmd1.Parameters.Add("@id", SqlDbType.Int).Value = appointmentId;
                            previousStatus = cmd1.ExecuteScalar() as string;
                        }

                        if (previousStatus == null)
                        {
                            tx.Rollback();
                            return false;   // not found, or already finished
                        }

                        using (var cmd2 = new SqlCommand(@"
                            INSERT INTO ClinicAuditLog (AppointmentId, ActionTaken, PerformedBy)
                            VALUES (@appId, @action, @user);", conn, tx))
                        {
                            cmd2.Parameters.Add("@appId", SqlDbType.Int).Value = appointmentId;
                            cmd2.Parameters.Add("@action", SqlDbType.NVarChar, 100).Value =
                                $"Status changed: {previousStatus} → {Appointment.StatusCancelled}";
                            cmd2.Parameters.Add("@user", SqlDbType.NVarChar, 50).Value = performedBy;
                            cmd2.ExecuteNonQuery();
                        }

                        tx.Commit();
                        return true;
                    }
                    catch (SqlException ex)
                    {
                        try { tx.Rollback(); }
                        catch (Exception rbEx) { System.Diagnostics.Debug.WriteLine("[Tx] rollback skipped (connection already broken, SQL Server rolls back automatically): " + rbEx.Message); }
                        throw new Exception(DatabaseHelper.TranslateSqlException(ex), ex);
                    }
                    catch (Exception)
                    {
                        try { tx.Rollback(); }
                        catch (Exception rbEx) { System.Diagnostics.Debug.WriteLine("[Tx] rollback skipped (connection already broken, SQL Server rolls back automatically): " + rbEx.Message); }
                        throw;
                    }
                }
            }
        }

        public Task<bool> CancelAsync(int appointmentId, string performedBy = "System")
            => Task.Run(() => Cancel(appointmentId, performedBy));

        /// <summary>Permanently deletes an appointment, but only if it is Cancelled.</summary>
        public bool DeleteCancelled(int appointmentId)
        {
            // Both deletes run in one transaction, and the audit rows are only removed when the
            // appointment really is Cancelled, so a non-cancelled record never loses its history.
            using (var conn = new SqlConnection(DatabaseHelper.ConnectionString))
            {
                conn.Open();
                using (SqlTransaction tx = conn.BeginTransaction())
                {
                    try
                    {
                        using (var cmd1 = new SqlCommand(
                            @"DELETE FROM ClinicAuditLog
                              WHERE AppointmentId = @id
                                AND EXISTS (SELECT 1 FROM Appointments
                                            WHERE AppointmentId = @id AND Status = 'Cancelled');", conn, tx))
                        {
                            cmd1.Parameters.Add("@id", SqlDbType.Int).Value = appointmentId;
                            cmd1.ExecuteNonQuery();
                        }

                        int rows;
                        using (var cmd2 = new SqlCommand(
                            "DELETE FROM Appointments WHERE AppointmentId = @id AND Status = 'Cancelled';", conn, tx))
                        {
                            cmd2.Parameters.Add("@id", SqlDbType.Int).Value = appointmentId;
                            rows = cmd2.ExecuteNonQuery();
                        }

                        tx.Commit();
                        return rows > 0;
                    }
                    catch (SqlException ex)
                    {
                        try { tx.Rollback(); }
                        catch (Exception rbEx) { System.Diagnostics.Debug.WriteLine("[Tx] rollback skipped (connection already broken, SQL Server rolls back automatically): " + rbEx.Message); }
                        throw new Exception(DatabaseHelper.TranslateSqlException(ex), ex);
                    }
                    catch (Exception)
                    {
                        try { tx.Rollback(); }
                        catch (Exception rbEx) { System.Diagnostics.Debug.WriteLine("[Tx] rollback skipped (connection already broken, SQL Server rolls back automatically): " + rbEx.Message); }
                        throw;
                    }
                }
            }
        }

        public Task<bool> DeleteCancelledAsync(int appointmentId) => Task.Run(() => DeleteCancelled(appointmentId));

        // ── Waiting Queue ─────────────────────────────────────────────────────
        public List<Appointment> GetTodayQueue()
        {
            string sql = SelectJoined + $@"
                WHERE a.AppointmentDate = @today AND a.Status IN {ActiveStatusList};";
            try
            {
                using (var conn = new SqlConnection(DatabaseHelper.ConnectionString))
                {
                    conn.Open();
                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.Add("@today", SqlDbType.Date).Value = DateTime.Today;
                        using (var adapter = new SqlDataAdapter(cmd))
                        {
                            DataTable dt = new DataTable();
                            adapter.Fill(dt);

                            return dt.Rows.Cast<DataRow>()
                                     .Select(MapRow)
                                     .OrderBy(a => a.Status == Appointment.StatusInConsultation ? 0
                                                 : a.Status == Appointment.StatusWaiting ? 1 : 2)
                                     .ThenBy(a => a.QueueNumber ?? int.MaxValue)
                                     .ThenBy(a => a.SlotTime)
                                     .ToList();
                        }
                    }
                }
            }
            catch (SqlException ex)
            {
                throw new Exception(DatabaseHelper.TranslateSqlException(ex), ex);
            }
        }

        public Task<List<Appointment>> GetTodayQueueAsync() => Task.Run(() => GetTodayQueue());

        /// <summary>Number of appointments completed today (ExecuteScalar – connected).</summary>
        public int GetCompletedTodayCount()
        {
            try
            {
                object r = DatabaseHelper.ExecuteScalar(
                    "SELECT COUNT(1) FROM Appointments WHERE AppointmentDate = @today AND Status = 'Completed';",
                    cmd => cmd.Parameters.Add("@today", SqlDbType.Date).Value = DateTime.Today);
                return Convert.ToInt32(r);
            }
            catch (SqlException ex)
            {
                throw new Exception(DatabaseHelper.TranslateSqlException(ex), ex);
            }
        }

        public Task<int> GetCompletedTodayCountAsync() => Task.Run(() => GetCompletedTodayCount());

        /// <summary>
        /// Check-in: Scheduled -> Waiting, assigning the next sequential ticket number.
        /// Uses ChangeStatus which wraps in a SqlTransaction with audit logging.
        /// </summary>
        public bool CheckIn(int appointmentId, string performedBy = "System")
        {
            return ChangeStatus(appointmentId, Appointment.StatusScheduled, Appointment.StatusWaiting, performedBy);
        }

        public Task<bool> CheckInAsync(int appointmentId, string performedBy = "System")
            => Task.Run(() => CheckIn(appointmentId, performedBy));

        // ── Reports (SqlDataAdapter – Disconnected) ───────────────────────────
        public ClinicReport GetReport(DateTime from, DateTime to)
        {
            var report = new ClinicReport();
            string sql = @"
                SELECT d.FullName AS DoctorName, d.Specialty,
                       COUNT(a.AppointmentId)                                         AS Total,
                       SUM(CASE WHEN a.Status = 'Completed' THEN 1 ELSE 0 END)        AS Completed,
                       SUM(CASE WHEN a.Status = 'Cancelled' THEN 1 ELSE 0 END)        AS Cancelled,
                       SUM(CASE WHEN a.Status = 'Completed' THEN d.ConsultationFee ELSE 0 END) AS Revenue
                FROM   Appointments a
                JOIN   Doctors d ON d.DoctorId = a.DoctorId
                WHERE  a.AppointmentDate BETWEEN @from AND @to
                GROUP  BY d.DoctorId, d.FullName, d.Specialty
                ORDER  BY Total DESC, d.FullName;";
            try
            {
                using (var conn = new SqlConnection(DatabaseHelper.ConnectionString))
                {
                    conn.Open();
                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.Add("@from", SqlDbType.Date).Value = from.Date;
                        cmd.Parameters.Add("@to", SqlDbType.Date).Value = to.Date;

                        using (var adapter = new SqlDataAdapter(cmd))
                        {
                            DataTable dt = new DataTable();
                            adapter.Fill(dt);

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
                        }
                    }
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
            catch (SqlException ex)
            {
                throw new Exception(DatabaseHelper.TranslateSqlException(ex), ex);
            }
        }

        public Task<ClinicReport> GetReportAsync(DateTime from, DateTime to) => Task.Run(() => GetReport(from, to));

        // ── Mapping helpers ───────────────────────────────────────────────────
        private static object NotesValue(string notes) =>
            string.IsNullOrWhiteSpace(notes) ? (object)DBNull.Value : notes.Trim();

        private static int ToInt(object v) => v == null || v == DBNull.Value ? 0 : Convert.ToInt32(v);
        private static decimal ToDecimal(object v) => v == null || v == DBNull.Value ? 0m : Convert.ToDecimal(v);

        private static Appointment MapRow(DataRow row)
        {
            return new Appointment
            {
                AppointmentID   = Convert.ToInt32(row["AppointmentId"]),
                PatientID       = Convert.ToInt32(row["PatientId"]),
                DoctorID        = Convert.ToInt32(row["DoctorId"]),
                AppointmentDate = Convert.ToDateTime(row["AppointmentDate"]),
                TimeSlot        = row["TimeSlot"].ToString(),
                Status          = row["Status"].ToString(),
                QueueNumber     = row["TicketNumber"] == DBNull.Value ? (int?)null : Convert.ToInt32(row["TicketNumber"]),
                // Check-in time comes from the audit log entry written when the status moved to Waiting.
                CheckInTime     = row["CheckInTime"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(row["CheckInTime"]),
                Notes           = row["Notes"] == DBNull.Value ? null : row["Notes"].ToString(),
                CreatedAt       = Convert.ToDateTime(row["CreatedAt"]),
                PatientName     = row["PatientName"].ToString(),
                DoctorName      = row["DoctorName"].ToString(),
                Specialty       = row["Specialty"].ToString(),
                ConsultationFee = ToDecimal(row["ConsultationFee"])
            };
        }
    }
}
