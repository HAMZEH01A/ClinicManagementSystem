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
    /// Data Access Layer for Patients, powered by SQL Server LocalDB.
    /// Uses SqlDataAdapter + DataTable (disconnected) for reads
    /// and parameterized SqlCommand for writes.
    /// Includes explicit SqlException handling.
    /// </summary>
    public class PatientDAL
    {
        // ── Get All (SqlDataAdapter – Disconnected) ───────────────────────────
        public List<Patient> GetAll()
        {
            var list = new List<Patient>();
            string sql = @"SELECT PatientId, FullName, Gender, DateOfBirth, Phone,
                                  Address, MedicalHistory
                           FROM   Patients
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

        public Task<List<Patient>> GetAllAsync() => Task.Run(() => GetAll());

        // ── Search (SqlDataAdapter – Disconnected) ────────────────────────────
        public List<Patient> Search(string keyword, string filterGender = null)
        {
            var list = new List<Patient>();
            string sql = @"SELECT PatientId, FullName, Gender, DateOfBirth, Phone,
                                  Address, MedicalHistory
                           FROM   Patients
                           WHERE  (@keyword IS NULL OR FullName LIKE @keyword
                                   OR Phone LIKE @keyword OR Address LIKE @keyword)
                             AND  (@gender  IS NULL OR Gender = @gender)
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
                        cmd.Parameters.Add("@gender", SqlDbType.NVarChar, 10).Value =
                            string.IsNullOrWhiteSpace(filterGender) ? (object)DBNull.Value : filterGender;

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

        public Task<List<Patient>> SearchAsync(string keyword, string filterGender = null)
            => Task.Run(() => Search(keyword, filterGender));

        // ── Get By ID ─────────────────────────────────────────────────────────
        public Patient GetById(int patientId)
        {
            string sql = @"SELECT PatientId, FullName, Gender, DateOfBirth, Phone,
                                  Address, MedicalHistory
                           FROM   Patients WHERE PatientId = @id;";
            try
            {
                DataTable dt = DatabaseHelper.GetDataTable(sql,
                    cmd => cmd.Parameters.Add("@id", SqlDbType.Int).Value = patientId);
                return dt.Rows.Count > 0 ? MapRow(dt.Rows[0]) : null;
            }
            catch (SqlException ex)
            {
                throw new Exception(DatabaseHelper.TranslateSqlException(ex), ex);
            }
        }

        // ── Insert ────────────────────────────────────────────────────────────
        public int Insert(Patient patient)
        {
            string sql = @"INSERT INTO Patients
                               (FullName, Gender, DateOfBirth, Phone, Address, MedicalHistory)
                           VALUES
                               (@name, @gender, @dob, @phone, @address, @notes);
                           SELECT SCOPE_IDENTITY();";
            try
            {
                object result = DatabaseHelper.ExecuteScalar(sql, cmd =>
                {
                    cmd.Parameters.Add("@name",    SqlDbType.NVarChar, 100).Value = patient.FullName ?? "";
                    cmd.Parameters.Add("@gender",  SqlDbType.NVarChar, 10).Value = patient.Gender ?? "Other";
                    cmd.Parameters.Add("@dob",     SqlDbType.Date).Value = patient.DateOfBirth;
                    cmd.Parameters.Add("@phone",   SqlDbType.NVarChar, 15).Value = patient.Phone ?? "";
                    cmd.Parameters.Add("@address", SqlDbType.NVarChar, 200).Value = patient.Address ?? "";
                    cmd.Parameters.Add("@notes",   SqlDbType.NVarChar, 500).Value =
                        string.IsNullOrWhiteSpace(patient.MedicalHistoryNotes)
                            ? (object)DBNull.Value : patient.MedicalHistoryNotes;
                });
                return Convert.ToInt32(result);
            }
            catch (SqlException ex)
            {
                throw new Exception(DatabaseHelper.TranslateSqlException(ex), ex);
            }
        }

        // ── Update ────────────────────────────────────────────────────
        public void Update(Patient patient)
        {
            string sql = @"UPDATE Patients SET
                               FullName        = @name,
                               Gender          = @gender,
                               DateOfBirth     = @dob,
                               Phone           = @phone,
                               Address         = @address,
                               MedicalHistory  = @notes
                           WHERE PatientId = @id;";
            try
            {
                DatabaseHelper.ExecuteNonQuery(sql, cmd =>
                {
                    cmd.Parameters.Add("@name",    SqlDbType.NVarChar, 100).Value = patient.FullName ?? "";
                    cmd.Parameters.Add("@gender",  SqlDbType.NVarChar, 10).Value = patient.Gender ?? "Other";
                    cmd.Parameters.Add("@dob",     SqlDbType.Date).Value = patient.DateOfBirth;
                    cmd.Parameters.Add("@phone",   SqlDbType.NVarChar, 15).Value = patient.Phone ?? "";
                    cmd.Parameters.Add("@address", SqlDbType.NVarChar, 200).Value = patient.Address ?? "";
                    cmd.Parameters.Add("@notes",   SqlDbType.NVarChar, 500).Value =
                        string.IsNullOrWhiteSpace(patient.MedicalHistoryNotes)
                            ? (object)DBNull.Value : patient.MedicalHistoryNotes;
                    cmd.Parameters.Add("@id",      SqlDbType.Int).Value = patient.PatientID;
                });
            }
            catch (SqlException ex)
            {
                throw new Exception(DatabaseHelper.TranslateSqlException(ex), ex);
            }
        }

        // ── Delete (hard delete; FK protection via SqlException 547) ──────────
        public void Delete(int patientId)
        {
            string sql = "DELETE FROM Patients WHERE PatientId = @id;";
            try
            {
                DatabaseHelper.ExecuteNonQuery(sql,
                    cmd => cmd.Parameters.Add("@id", SqlDbType.Int).Value = patientId);
            }
            catch (SqlException ex)
            {
                throw new Exception(DatabaseHelper.TranslateSqlException(ex), ex);
            }
        }

        // ── Duplicate Phone Check (ExecuteScalar – Connected) ─────────────────
        public bool PhoneExists(string phone, int excludeId = 0)
        {
            object result = DatabaseHelper.ExecuteScalar(
                "SELECT COUNT(1) FROM Patients WHERE Phone=@phone AND PatientId<>@id;",
                cmd =>
                {
                    cmd.Parameters.Add("@phone", SqlDbType.NVarChar, 15).Value = phone ?? "";
                    cmd.Parameters.Add("@id",    SqlDbType.Int).Value = excludeId;
                });
            return Convert.ToInt32(result) > 0;
        }

        // ── Get Count (ExecuteScalar – Connected) ─────────────────────────────
        public int GetCount()
        {
            object result = DatabaseHelper.ExecuteScalar(
                "SELECT COUNT(1) FROM Patients;");
            return Convert.ToInt32(result);
        }

        // ── Row Mapper ────────────────────────────────────────────────────────
        private Patient MapRow(DataRow row) => new Patient
        {
            PatientID           = Convert.ToInt32(row["PatientId"]),
            FullName            = row["FullName"].ToString(),
            Gender              = row["Gender"].ToString(),
            DateOfBirth         = Convert.ToDateTime(row["DateOfBirth"]),
            Phone               = row["Phone"].ToString(),
            Address             = row["Address"].ToString(),
            MedicalHistoryNotes = row["MedicalHistory"] == DBNull.Value
                                    ? null
                                    : row["MedicalHistory"].ToString(),
            IsActive            = true,
            CreatedAt           = DateTime.Now
        };
    }
}
