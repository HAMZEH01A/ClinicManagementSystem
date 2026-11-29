using System;
using System.Windows.Forms;
using ClinicManagementSystem.Database;
using Microsoft.Data.SqlClient;

namespace ClinicManagementSystem
{
    /// <summary>
    /// Provisions ClinicManagementDB on the active SQL Server instance detected on the machine.
    /// Auto-starts MSSQLLocalDB if installed, creates the database, defines all relational tables,
    /// and seeds authentic Egyptian records.
    /// </summary>
    public static class DatabaseInitializer
    {
        // ── Task 2: Auto-Start LocalDB If Installed ───────────────────────────
        /// <summary>
        /// Attempts to start MSSQLLocalDB silently via sqllocaldb start MSSQLLocalDB
        /// with a 3-second timeout. Never blocks or throws if sqllocaldb.exe is absent.
        /// </summary>
        private static void TryStartLocalDb()
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "sqllocaldb",
                    Arguments = "start MSSQLLocalDB",
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using var proc = System.Diagnostics.Process.Start(psi);
                proc?.WaitForExit(3000);
            }
            catch
            {
                // Ignore if sqllocaldb is not installed; DatabaseHelper will probe .\SQLEXPRESS or localhost
            }
        }

        // ── Main Initialization Method ────────────────────────────────────────
        /// <summary>
        /// Discovers the active SQL Server instance, creates ClinicManagementDB if missing,
        /// creates tables with constraints, and seeds authentic Egyptian sample records.
        /// If no SQL Server engine is reachable, displays clear setup guidance.
        /// </summary>
        public static bool Initialize()
        {
            // 1. Attempt to start LocalDB if installed
            TryStartLocalDb();

            // 2. Connect to master on the detected working server and create database
            try
            {
                using (var masterConn = new SqlConnection(DatabaseHelper.MasterConnectionString))
                {
                    masterConn.Open();
                    using (var cmd = new SqlCommand(
                        @"IF DB_ID('ClinicManagementDB') IS NULL CREATE DATABASE ClinicManagementDB;",
                        masterConn))
                    {
                        cmd.ExecuteNonQuery();
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("[DatabaseInitializer] Connection to master failed: " + ex.Message);

                // Task 3: Clear Setup Guidance if No SQL Server Engine Is Installed
                string notice = "Could not connect to any local SQL Server instance ((localdb)\\MSSQLLocalDB, .\\SQLEXPRESS, or localhost). Please install 'SQL Server Express LocalDB' via Visual Studio Installer or ensure the SQL Server service is running.";
                MessageBox.Show(notice, "Database Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            // 3. Connect to ClinicManagementDB and ensure schema + seed data
            try
            {
                using (var conn = new SqlConnection(DatabaseHelper.ConnectionString))
                {
                    conn.Open();

                    string ddl = @"
                        IF OBJECT_ID('dbo.Users', 'U') IS NULL
                        CREATE TABLE Users (
                            UserId       INT           IDENTITY(1,1) PRIMARY KEY,
                            Username     NVARCHAR(50)  NOT NULL UNIQUE,
                            PasswordHash NVARCHAR(100) NOT NULL,
                            Role         NVARCHAR(20)  NOT NULL
                                CHECK (Role IN ('Admin', 'Receptionist', 'Doctor'))
                        );

                        IF OBJECT_ID('dbo.Doctors', 'U') IS NULL
                        CREATE TABLE Doctors (
                            DoctorId        INT            IDENTITY(1,1) PRIMARY KEY,
                            FullName        NVARCHAR(100)  NOT NULL,
                            Specialty       NVARCHAR(80)   NOT NULL,
                            Phone           NVARCHAR(15)   NOT NULL,
                            Email           NVARCHAR(100),
                            WorkingDays     NVARCHAR(100),
                            ConsultationFee DECIMAL(10,2)  NOT NULL
                                CHECK (ConsultationFee >= 0)
                        );

                        IF OBJECT_ID('dbo.Patients', 'U') IS NULL
                        CREATE TABLE Patients (
                            PatientId       INT            IDENTITY(1,1) PRIMARY KEY,
                            FullName        NVARCHAR(100)  NOT NULL,
                            Gender          NVARCHAR(10)   NOT NULL
                                CHECK (Gender IN ('Male', 'Female', 'Other')),
                            DateOfBirth     DATE           NOT NULL,
                            Phone           NVARCHAR(15)   NOT NULL,
                            Address         NVARCHAR(200)  NOT NULL,
                            MedicalHistory  NVARCHAR(500)
                        );

                        IF OBJECT_ID('dbo.Appointments', 'U') IS NULL
                        CREATE TABLE Appointments (
                            AppointmentId   INT            IDENTITY(1,1) PRIMARY KEY,
                            PatientId       INT            NOT NULL
                                FOREIGN KEY REFERENCES Patients(PatientId) ON DELETE NO ACTION,
                            DoctorId        INT            NOT NULL
                                FOREIGN KEY REFERENCES Doctors(DoctorId)   ON DELETE NO ACTION,
                            AppointmentDate DATE           NOT NULL,
                            TimeSlot        NVARCHAR(20)   NOT NULL,
                            Status          NVARCHAR(20)   NOT NULL
                                DEFAULT 'Scheduled'
                                CHECK (Status IN ('Scheduled','Waiting','In Consultation','Completed','Cancelled')),
                            TicketNumber    INT            NULL,
                            CreatedAt       DATETIME       DEFAULT GETDATE()
                        );

                        IF OBJECT_ID('dbo.ClinicAuditLog', 'U') IS NULL
                        CREATE TABLE ClinicAuditLog (
                            LogId          INT            IDENTITY(1,1) PRIMARY KEY,
                            AppointmentId  INT            NOT NULL
                                FOREIGN KEY REFERENCES Appointments(AppointmentId) ON DELETE NO ACTION,
                            ActionTaken    NVARCHAR(100)  NOT NULL,
                            PerformedBy    NVARCHAR(50)   NOT NULL,
                            LoggedAt       DATETIME       DEFAULT GETDATE()
                        );
                    ";

                    using (var cmd = new SqlCommand(ddl, conn))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    SeedUsers(conn);
                    SeedDoctors(conn);
                    SeedPatients(conn);
                    SeedAppointments(conn);
                }
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("[DatabaseInitializer] Schema creation failed: " + ex.Message);
                return false;
            }
        }

        /// <summary>Backward-compatible alias for Initialize().</summary>
        public static void EnsureDatabaseAndSchema() => Initialize();

        // ── Seed Users ────────────────────────────────────────────────────────
        private static void SeedUsers(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT COUNT(1) FROM Users;", conn))
            {
                int count = (int)cmd.ExecuteScalar();
                if (count > 0) return;
            }

            string hashAdmin = DatabaseHelper.HashPassword("admin123");
            string hashRec   = DatabaseHelper.HashPassword("rec123");
            string hashDoc   = DatabaseHelper.HashPassword("doc123");

            string sql = @"
                INSERT INTO Users (Username, PasswordHash, Role) VALUES
                (@u1, @h1, 'Admin'),
                (@u2, @h2, 'Receptionist'),
                (@u3, @h3, 'Receptionist'),
                (@u4, @h4, 'Doctor'),
                (@u5, @h5, 'Doctor');
            ";

            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.Add("@u1", System.Data.SqlDbType.NVarChar, 50).Value = "admin";
                cmd.Parameters.Add("@h1", System.Data.SqlDbType.NVarChar, 100).Value = hashAdmin;
                cmd.Parameters.Add("@u2", System.Data.SqlDbType.NVarChar, 50).Value = "receptionist";
                cmd.Parameters.Add("@h2", System.Data.SqlDbType.NVarChar, 100).Value = hashRec;
                cmd.Parameters.Add("@u3", System.Data.SqlDbType.NVarChar, 50).Value = "reception";
                cmd.Parameters.Add("@h3", System.Data.SqlDbType.NVarChar, 100).Value = hashRec;
                cmd.Parameters.Add("@u4", System.Data.SqlDbType.NVarChar, 50).Value = "doctor";
                cmd.Parameters.Add("@h4", System.Data.SqlDbType.NVarChar, 100).Value = hashDoc;
                cmd.Parameters.Add("@u5", System.Data.SqlDbType.NVarChar, 50).Value = "dr.tarek";
                cmd.Parameters.Add("@h5", System.Data.SqlDbType.NVarChar, 100).Value = hashDoc;
                cmd.ExecuteNonQuery();
            }
        }

        // ── Seed Doctors ──────────────────────────────────────────────────────
        private static void SeedDoctors(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT COUNT(1) FROM Doctors;", conn))
            {
                int count = (int)cmd.ExecuteScalar();
                if (count > 0) return;
            }

            string sql = @"
                INSERT INTO Doctors (FullName, Specialty, Phone, Email, WorkingDays, ConsultationFee) VALUES
                ('Dr. Tarek El-Gendy',   'Cardiology',        '01001122334', 't.elgendy@mustclinic.eg',   'Sun, Tue, Thu',    500.00),
                ('Dr. Heba Abdelaziz',   'Pediatrics',        '01112233445', 'h.abdelaziz@mustclinic.eg', 'Sat, Mon, Wed',    350.00),
                ('Dr. Karim El-Shazly',  'Orthopedics',       '01223344556', 'k.elshazly@mustclinic.eg',  'Sun, Mon, Wed',    450.00),
                ('Dr. Mariam Farouk',    'Dermatology',       '01554433221', 'm.farouk@mustclinic.eg',    'Sat, Tue, Thu',    400.00),
                ('Dr. Hossam Badawy',    'Internal Medicine', '01066778899', 'h.badawy@mustclinic.eg',    'Daily except Fri', 300.00);
            ";

            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.ExecuteNonQuery();
            }
        }

        // ── Seed Patients ─────────────────────────────────────────────────────
        private static void SeedPatients(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT COUNT(1) FROM Patients;", conn))
            {
                int count = (int)cmd.ExecuteScalar();
                if (count > 0) return;
            }

            string sql = @"
                INSERT INTO Patients (FullName, Gender, DateOfBirth, Phone, Address, MedicalHistory) VALUES
                ('Ahmed Mahmoud El-Sayed',    'Male',   '1985-03-15', '01012345678', 'Al-Motamayez District, 6th of October City', 'Hypertension, regular medication'),
                ('Nourhan Tarek Ibrahim',     'Female', '1992-07-22', '01123456789', 'Sheikh Zayed City, District 4, Giza',        'No known allergies'),
                ('Mohamed Abdelrahman Ali',   'Male',   '1965-09-12', '01234567890', 'Dokki, Mossadak St, Giza',                   'Knee arthroscopy (2020)'),
                ('Sara Khaled Mostafa',       'Female', '2001-05-30', '01551234567', 'Nasr City, Makram Ebeid St, Cairo',           'Seasonal asthma'),
                ('Youssef Adel Hassan',       'Male',   '1978-11-08', '01098765432', 'Maadi, Road 9, Cairo',                        'Type 2 Diabetes'),
                ('Mona Hany Soliman',         'Female', '1990-01-25', '01187654321', 'Heliopolis, El-Merghany St, Cairo',           'Routine checkup, healthy'),
                ('Omar Sherif Mansour',       'Male',   '2010-06-18', '01276543210', 'First Settlement, New Cairo',                 'Childhood vaccinations current');
            ";

            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.ExecuteNonQuery();
            }
        }

        // ── Seed Appointments ─────────────────────────────────────────────────
        private static void SeedAppointments(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT COUNT(1) FROM Appointments;", conn))
            {
                int count = (int)cmd.ExecuteScalar();
                if (count > 0) return;
            }

            int LookupId(string table, string idCol, string name)
            {
                using (var cmd2 = new SqlCommand(
                    $"SELECT TOP 1 {idCol} FROM {table} WHERE FullName = @n;", conn))
                {
                    cmd2.Parameters.Add("@n", System.Data.SqlDbType.NVarChar, 100).Value = name;
                    object r = cmd2.ExecuteScalar();
                    return r == null || r == DBNull.Value ? 0 : Convert.ToInt32(r);
                }
            }

            int dTarek  = LookupId("Doctors",  "DoctorId",  "Dr. Tarek El-Gendy");
            int dHeba   = LookupId("Doctors",  "DoctorId",  "Dr. Heba Abdelaziz");
            int dKarim  = LookupId("Doctors",  "DoctorId",  "Dr. Karim El-Shazly");
            int dMariam = LookupId("Doctors",  "DoctorId",  "Dr. Mariam Farouk");
            int dHossam = LookupId("Doctors",  "DoctorId",  "Dr. Hossam Badawy");

            int pAhmed   = LookupId("Patients", "PatientId", "Ahmed Mahmoud El-Sayed");
            int pNourhan = LookupId("Patients", "PatientId", "Nourhan Tarek Ibrahim");
            int pMohamed = LookupId("Patients", "PatientId", "Mohamed Abdelrahman Ali");
            int pSara    = LookupId("Patients", "PatientId", "Sara Khaled Mostafa");
            int pYoussef = LookupId("Patients", "PatientId", "Youssef Adel Hassan");
            int pMona    = LookupId("Patients", "PatientId", "Mona Hany Soliman");
            int pOmar    = LookupId("Patients", "PatientId", "Omar Sherif Mansour");

            int[] all = { dTarek, dHeba, dKarim, dMariam, dHossam,
                          pAhmed, pNourhan, pMohamed, pSara, pYoussef, pMona, pOmar };
            foreach (int v in all)
                if (v == 0) return;

            string D(int offset) => DateTime.Today.AddDays(offset).ToString("yyyy-MM-dd");

            var rows = new (int p, int d, string date, string slot, string status)[]
            {
                (pAhmed,   dTarek,  D(-20), "09:00 AM", "Completed"),
                (pYoussef, dHossam, D(-18), "10:00 AM", "Completed"),
                (pNourhan, dMariam, D(-15), "11:00 AM", "Completed"),
                (pMohamed, dKarim,  D(-12), "01:00 PM", "Completed"),
                (pOmar,    dHeba,   D(-10), "09:30 AM", "Completed"),
                (pSara,    dHossam, D(-8),  "02:30 PM", "Cancelled"),
                (pMona,    dTarek,  D(-6),  "09:00 AM", "Completed"),
                (pAhmed,   dHossam, D(-4),  "04:00 PM", "Cancelled"),
                (pMohamed, dKarim,  D(-2),  "10:00 AM", "Completed"),
                (pAhmed,   dTarek,  D(0),   "09:00 AM", "Scheduled"),
                (pNourhan, dHeba,   D(0),   "09:30 AM", "Scheduled"),
                (pSara,    dHossam, D(0),   "10:00 AM", "Scheduled"),
                (pYoussef, dHossam, D(0),   "11:00 AM", "Scheduled"),
                (pMona,    dMariam, D(0),   "01:00 PM", "Scheduled"),
                (pOmar,    dHeba,   D(1),   "09:30 AM", "Scheduled"),
                (pMohamed, dKarim,  D(2),   "02:30 PM", "Scheduled"),
            };

            using (var tx = conn.BeginTransaction())
            {
                try
                {
                    foreach (var r in rows)
                    {
                        using (var ins = new SqlCommand(
                            @"INSERT INTO Appointments (PatientId, DoctorId, AppointmentDate, TimeSlot, Status)
                              VALUES (@p, @d, @date, @slot, @status);", conn, tx))
                        {
                            ins.Parameters.Add("@p",      System.Data.SqlDbType.Int).Value = r.p;
                            ins.Parameters.Add("@d",      System.Data.SqlDbType.Int).Value = r.d;
                            ins.Parameters.Add("@date",   System.Data.SqlDbType.Date).Value = DateTime.Parse(r.date);
                            ins.Parameters.Add("@slot",   System.Data.SqlDbType.NVarChar, 20).Value = r.slot;
                            ins.Parameters.Add("@status", System.Data.SqlDbType.NVarChar, 20).Value = r.status;
                            ins.ExecuteNonQuery();
                        }
                    }
                    tx.Commit();
                }
                catch
                {
                    tx.Rollback();
                    throw;
                }
            }
        }
    }
}
