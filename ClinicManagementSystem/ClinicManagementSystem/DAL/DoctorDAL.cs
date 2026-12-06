using System;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;
using ClinicManagementSystem.Database;
using ClinicManagementSystem.Models;
using Microsoft.Data.SqlClient;

namespace ClinicManagementSystem.DAL
{
    /// <summary>
    /// Data Access Layer for Doctors, powered by SQL Server LocalDB.
    /// Uses SqlDataAdapter + DataTable (disconnected) for reads
    /// and parameterized SqlCommand for writes.
    /// Includes explicit SqlException handling.
    /// </summary>
    public class DoctorDAL
    {
        // ── Get All (SqlDataAdapter – Disconnected) ───────────────────────────
        public List<Doctor> GetAll()
        {
            var list = new List<Doctor>();
            string sql = @"SELECT DoctorId, FullName, Specialty, Phone, Email,
                                  WorkingDays, ConsultationFee
                           FROM   Doctors
                           ORDER  BY FullName ASC;";
            try
            {
                using (var conn = new SqlConnection(DatabaseHelper.ConnectionString))
                {
                    conn.Open();
                    using (var cmd = new SqlCommand(sql, conn))
                    using (var adapter = new SqlDataAdapter(cmd))
                    {
                        DataTable dt = new DataTable();
                        adapter.Fill(dt);
                        foreach (DataRow row in dt.Rows)
                            list.Add(MapRow(row));
                    }
                }
            }
            catch (SqlException ex)
            {
                throw new Exception(DatabaseHelper.TranslateSqlException(ex), ex);
            }
            return list;
        }

        public Task<List<Doctor>> GetAllAsync() => Task.Run(() => GetAll());

        // ── Search (SqlDataAdapter – Disconnected) ────────────────────────────
        public List<Doctor> Search(string keyword, string filterSpecialty = null)
        {
            var list = new List<Doctor>();
            string sql = @"SELECT DoctorId, FullName, Specialty, Phone, Email,
                                  WorkingDays, ConsultationFee
                           FROM   Doctors
                           WHERE  (@keyword IS NULL OR FullName LIKE @keyword
                                   OR Specialty LIKE @keyword OR Phone LIKE @keyword)
                             AND  (@specialty IS NULL OR Specialty = @specialty)
                           ORDER  BY FullName ASC;";
            try
            {
                using (var conn = new SqlConnection(DatabaseHelper.ConnectionString))
                {
                    conn.Open();
                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.Add("@keyword", SqlDbType.NVarChar, 200).Value =
                            string.IsNullOrWhiteSpace(keyword) ? (object)DBNull.Value : $"%{keyword}%";
                        cmd.Parameters.Add("@specialty", SqlDbType.NVarChar, 80).Value =
                            string.IsNullOrWhiteSpace(filterSpecialty) ? (object)DBNull.Value : filterSpecialty;

                        using (var adapter = new SqlDataAdapter(cmd))
                        {
                            DataTable dt = new DataTable();
                            adapter.Fill(dt);
                            foreach (DataRow row in dt.Rows)
                                list.Add(MapRow(row));
                        }
                    }
                }
            }
            catch (SqlException ex)
            {
                throw new Exception(DatabaseHelper.TranslateSqlException(ex), ex);
            }
            return list;
        }

        public Task<List<Doctor>> SearchAsync(string keyword, string filterSpecialty = null)
            => Task.Run(() => Search(keyword, filterSpecialty));

        // ── Get By ID ─────────────────────────────────────────────────────────
        public Doctor GetById(int doctorId)
        {
            string sql = @"SELECT DoctorId, FullName, Specialty, Phone, Email,
                                  WorkingDays, ConsultationFee
                           FROM   Doctors WHERE DoctorId = @id;";
            try
            {
                DataTable dt = DatabaseHelper.GetDataTable(sql,
                    cmd => cmd.Parameters.Add("@id", SqlDbType.Int).Value = doctorId);
                return dt.Rows.Count > 0 ? MapRow(dt.Rows[0]) : null;
            }
            catch (SqlException ex)
            {
                throw new Exception(DatabaseHelper.TranslateSqlException(ex), ex);
            }
        }

        // ── Insert ────────────────────────────────────────────────────────────
        public int Insert(Doctor doctor)
        {
            string sql = @"INSERT INTO Doctors
                               (FullName, Specialty, Phone, Email, WorkingDays, ConsultationFee)
                           VALUES
                               (@name, @specialty, @phone, @email, @days, @fee);
                           SELECT SCOPE_IDENTITY();";
            try
            {
                object result = DatabaseHelper.ExecuteScalar(sql, cmd =>
                {
                    cmd.Parameters.Add("@name",      SqlDbType.NVarChar, 100).Value = doctor.FullName ?? "";
                    cmd.Parameters.Add("@specialty", SqlDbType.NVarChar, 80).Value = doctor.Specialty ?? "";
                    cmd.Parameters.Add("@phone",     SqlDbType.NVarChar, 15).Value = doctor.Phone ?? "";
                    cmd.Parameters.Add("@email",     SqlDbType.NVarChar, 100).Value =
                        string.IsNullOrWhiteSpace(doctor.Email) ? (object)DBNull.Value : doctor.Email;
                    cmd.Parameters.Add("@days",      SqlDbType.NVarChar, 100).Value =
                        string.IsNullOrWhiteSpace(doctor.WorkingDays) ? (object)DBNull.Value : doctor.WorkingDays;
                    cmd.Parameters.Add("@fee",       SqlDbType.Decimal).Value = doctor.ConsultationFee;
                });
                return Convert.ToInt32(result);
            }
            catch (SqlException ex)
            {
                throw new Exception(DatabaseHelper.TranslateSqlException(ex), ex);
            }
        }

        // ── Update ────────────────────────────────────────────────────────────
        public void Update(Doctor doctor)
        {
            string sql = @"UPDATE Doctors SET
                               FullName        = @name,
                               Specialty       = @specialty,
                               Phone           = @phone,
                               Email           = @email,
                               WorkingDays     = @days,
                               ConsultationFee = @fee
                           WHERE DoctorId = @id;";
            try
            {
                DatabaseHelper.ExecuteNonQuery(sql, cmd =>
                {
                    cmd.Parameters.Add("@name",      SqlDbType.NVarChar, 100).Value = doctor.FullName ?? "";
                    cmd.Parameters.Add("@specialty", SqlDbType.NVarChar, 80).Value = doctor.Specialty ?? "";
                    cmd.Parameters.Add("@phone",     SqlDbType.NVarChar, 15).Value = doctor.Phone ?? "";
                    cmd.Parameters.Add("@email",     SqlDbType.NVarChar, 100).Value =
                        string.IsNullOrWhiteSpace(doctor.Email) ? (object)DBNull.Value : doctor.Email;
                    cmd.Parameters.Add("@days",      SqlDbType.NVarChar, 100).Value =
                        string.IsNullOrWhiteSpace(doctor.WorkingDays) ? (object)DBNull.Value : doctor.WorkingDays;
                    cmd.Parameters.Add("@fee",       SqlDbType.Decimal).Value = doctor.ConsultationFee;
                    cmd.Parameters.Add("@id",        SqlDbType.Int).Value = doctor.DoctorID;
                });
            }
            catch (SqlException ex)
            {
                throw new Exception(DatabaseHelper.TranslateSqlException(ex), ex);
            }
        }

        // ── Delete (hard delete; FK protection via SqlException 547) ──────────
        public void Delete(int doctorId)
        {
            string sql = "DELETE FROM Doctors WHERE DoctorId = @id;";
            try
            {
                DatabaseHelper.ExecuteNonQuery(sql,
                    cmd => cmd.Parameters.Add("@id", SqlDbType.Int).Value = doctorId);
            }
            catch (SqlException ex)
            {
                throw new Exception(DatabaseHelper.TranslateSqlException(ex), ex);
            }
        }

        // ── Get Distinct Specialties ──────────────────────────────────────────
        public List<string> GetSpecialties()
        {
            var list = new List<string>();
            try
            {
                DataTable dt = DatabaseHelper.GetDataTable(
                    "SELECT DISTINCT Specialty FROM Doctors ORDER BY Specialty;");
                foreach (DataRow row in dt.Rows)
                    list.Add(row[0].ToString());
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("[DoctorDAL] specialties lookup failed (non-critical): " + ex.Message); }
            return list;
        }

        // ── Duplicate Email Check (ExecuteScalar – Connected) ─────────────────
        public bool EmailExists(string email, int excludeId = 0)
        {
            object result = DatabaseHelper.ExecuteScalar(
                "SELECT COUNT(1) FROM Doctors WHERE Email=@email AND DoctorId<>@id;",
                cmd =>
                {
                    cmd.Parameters.Add("@email", SqlDbType.NVarChar, 100).Value = email;
                    cmd.Parameters.Add("@id",    SqlDbType.Int).Value = excludeId;
                });
            return Convert.ToInt32(result) > 0;
        }

        // ── Row Mapper ────────────────────────────────────────────────────────
        private Doctor MapRow(DataRow row) => new Doctor
        {
            DoctorID        = Convert.ToInt32(row["DoctorId"]),
            FullName        = row["FullName"].ToString(),
            Specialty       = row["Specialty"].ToString(),
            Phone           = row["Phone"].ToString(),
            Email           = row["Email"] == DBNull.Value ? "" : row["Email"].ToString(),
            WorkingDays     = row["WorkingDays"] == DBNull.Value ? "" : row["WorkingDays"].ToString(),
            ConsultationFee = Convert.ToDecimal(row["ConsultationFee"]),
            IsActive        = true,
            CreatedAt       = DateTime.Now
        };
    }
}
