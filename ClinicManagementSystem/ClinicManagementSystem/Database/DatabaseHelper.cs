using System;
using System.Data;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;

namespace ClinicManagementSystem.Database
{
    /// <summary>
    /// Centralized database helper powered by local SQLite (DoctorAppointment.db).
    /// Fully localized for Misr University for Science & Technology (MUST), Egypt.
    /// Automatically initializes and auto-refreshes seed data to Egyptian records.
    /// </summary>
    public static class DatabaseHelper
    {
        private static readonly string DbFilePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "DoctorAppointment.db");
        private static readonly string ConnectionString = $"Data Source={DbFilePath};";
        private static bool _isInitialized = false;
        private static readonly object _initLock = new object();

        public static string ConnString => ConnectionString;
        public static string DatabasePath => DbFilePath;

        public static void InitializeDatabase()
        {
            if (_isInitialized) return;

            lock (_initLock)
            {
                if (_isInitialized) return;

                using (var conn = new SqliteConnection(ConnectionString))
                {
                    conn.Open();

                    // 1. Create Tables
                    string ddl = @"
                        CREATE TABLE IF NOT EXISTS Users (
                            UserID INTEGER PRIMARY KEY AUTOINCREMENT,
                            Username TEXT NOT NULL UNIQUE,
                            PasswordHash TEXT NOT NULL,
                            Role TEXT NOT NULL CHECK (Role IN ('Admin', 'Receptionist', 'Doctor')),
                            IsActive INTEGER NOT NULL DEFAULT 1,
                            CreatedAt TEXT NOT NULL DEFAULT (datetime('now','localtime'))
                        );

                        CREATE TABLE IF NOT EXISTS Doctors (
                            DoctorID INTEGER PRIMARY KEY AUTOINCREMENT,
                            FullName TEXT NOT NULL,
                            Specialty TEXT NOT NULL,
                            Phone TEXT NOT NULL,
                            Email TEXT NOT NULL UNIQUE,
                            WorkingDays TEXT NOT NULL,
                            ConsultationFee REAL NOT NULL,
                            IsActive INTEGER NOT NULL DEFAULT 1,
                            CreatedAt TEXT NOT NULL DEFAULT (datetime('now','localtime'))
                        );

                        CREATE TABLE IF NOT EXISTS Patients (
                            PatientID INTEGER PRIMARY KEY AUTOINCREMENT,
                            FullName TEXT NOT NULL,
                            Gender TEXT NOT NULL CHECK (Gender IN ('Male', 'Female', 'Other')),
                            DateOfBirth TEXT NOT NULL,
                            Phone TEXT NOT NULL,
                            Address TEXT NOT NULL,
                            MedicalHistoryNotes TEXT NULL,
                            IsActive INTEGER NOT NULL DEFAULT 1,
                            CreatedAt TEXT NOT NULL DEFAULT (datetime('now','localtime'))
                        );

                        CREATE TABLE IF NOT EXISTS Appointments (
                            AppointmentID INTEGER PRIMARY KEY AUTOINCREMENT,
                            PatientID INTEGER NOT NULL REFERENCES Patients(PatientID),
                            DoctorID INTEGER NOT NULL REFERENCES Doctors(DoctorID),
                            AppointmentDate TEXT NOT NULL,
                            TimeSlot TEXT NOT NULL,
                            Status TEXT NOT NULL DEFAULT 'Scheduled' CHECK (Status IN ('Scheduled','Waiting','In Consultation','Completed','Cancelled')),
                            QueueNumber INTEGER NULL,
                            CheckInTime TEXT NULL,
                            Notes TEXT NULL,
                            CreatedAt TEXT NOT NULL DEFAULT (datetime('now','localtime'))
                        );
                    ";

                    using (var cmd = new SqliteCommand(ddl, conn))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    // 1b. Migration: older databases have an Appointments table without the
                    //     'In Consultation' status or the queue columns. SQLite cannot ALTER a
                    //     CHECK constraint, so the table is rebuilt and existing rows are copied.
                    MigrateAppointmentsTable(conn);

                    // 2. Migration Check: Detect old Saudi seed data and purge it for clean Egypt re-seed
                    bool needsEgyptMigration = false;
                    using (var cmdCheckOld = new SqliteCommand("SELECT COUNT(1) FROM Patients WHERE Address LIKE '%Riyadh%' OR Phone LIKE '05%';", conn))
                    {
                        long oldSaudiPatients = (long)cmdCheckOld.ExecuteScalar();
                        if (oldSaudiPatients > 0) needsEgyptMigration = true;
                    }
                    using (var cmdCheckDoc = new SqliteCommand("SELECT COUNT(1) FROM Doctors WHERE Phone LIKE '05%';", conn))
                    {
                        long oldSaudiDocs = (long)cmdCheckDoc.ExecuteScalar();
                        if (oldSaudiDocs > 0) needsEgyptMigration = true;
                    }

                    if (needsEgyptMigration)
                    {
                        using (var cmdPurge = new SqliteCommand("DELETE FROM Appointments; DELETE FROM Doctors; DELETE FROM Patients;", conn))
                        {
                            cmdPurge.ExecuteNonQuery();
                        }
                    }

                    // 3. Seed Users if empty
                    using (var cmdCheck = new SqliteCommand("SELECT COUNT(1) FROM Users;", conn))
                    {
                        long userCount = (long)cmdCheck.ExecuteScalar();
                        if (userCount == 0)
                        {
                            string hashAdmin123 = HashPassword("admin123");
                            string hashPassword123 = HashPassword("password123");

                            string seedUsers = @"
                                INSERT INTO Users (Username, PasswordHash, Role) VALUES
                                ('admin', @hashAdmin123, 'Admin'),
                                ('admin_alt', @hashPassword123, 'Admin'),
                                ('receptionist', @hashPassword123, 'Receptionist'),
                                ('doctor1', @hashPassword123, 'Doctor');
                            ";

                            using (var cmdSeed = new SqliteCommand(seedUsers, conn))
                            {
                                cmdSeed.Parameters.AddWithValue("@hashAdmin123", hashAdmin123);
                                cmdSeed.Parameters.AddWithValue("@hashPassword123", hashPassword123);
                                cmdSeed.ExecuteNonQuery();
                            }
                        }
                    }

                    // 3b. Guarantee the demo accounts exist with the right role on every startup
                    //     (also repairs databases created by older builds).
                    EnsureDemoAccounts(conn);

                    // 4. Seed Doctors with Egyptian Data (Misr University MUST Clinic)
                    using (var cmdCheck = new SqliteCommand("SELECT COUNT(1) FROM Doctors;", conn))
                    {
                        long docCount = (long)cmdCheck.ExecuteScalar();
                        if (docCount == 0)
                        {
                            string seedDoctors = @"
                                INSERT INTO Doctors (FullName, Specialty, Phone, Email, WorkingDays, ConsultationFee) VALUES
                                ('Dr. Tarek El-Gendy', 'Cardiology', '01001122334', 't.elgendy@mustclinic.eg', 'Sun, Tue, Thu', 500.00),
                                ('Dr. Heba Abdelaziz', 'Pediatrics', '01112233445', 'h.abdelaziz@mustclinic.eg', 'Sat, Mon, Wed', 350.00),
                                ('Dr. Karim El-Shazly', 'Orthopedics', '01223344556', 'k.elshazly@mustclinic.eg', 'Sun, Mon, Wed', 450.00),
                                ('Dr. Mariam Farouk', 'Dermatology', '01554433221', 'm.farouk@mustclinic.eg', 'Sat, Tue, Thu', 400.00),
                                ('Dr. Hossam Badawy', 'Internal Medicine', '01066778899', 'h.badawy@mustclinic.eg', 'Daily except Fri', 300.00);
                            ";
                            using (var cmdSeed = new SqliteCommand(seedDoctors, conn))
                            {
                                cmdSeed.ExecuteNonQuery();
                            }
                        }
                    }

                    // 5. Seed Patients with Egyptian Data (Cairo / Giza / 6th of October)
                    using (var cmdCheck = new SqliteCommand("SELECT COUNT(1) FROM Patients;", conn))
                    {
                        long patCount = (long)cmdCheck.ExecuteScalar();
                        if (patCount == 0)
                        {
                            string seedPatients = @"
                                INSERT INTO Patients (FullName, Gender, DateOfBirth, Phone, Address, MedicalHistoryNotes) VALUES
                                ('Ahmed Mahmoud El-Sayed', 'Male', '1985-03-15', '01012345678', 'Al-Motamayez District, 6th of October City', 'Hypertension, regular medication'),
                                ('Nourhan Tarek Ibrahim', 'Female', '1992-07-22', '01123456789', 'Sheikh Zayed City, District 4, Giza', 'No known allergies'),
                                ('Mohamed Abdelrahman Ali', 'Male', '1965-09-12', '01234567890', 'Dokki, Mossadak St, Giza', 'Knee arthroscopy (2020)'),
                                ('Sara Khaled Mostafa', 'Female', '2001-05-30', '01551234567', 'Nasr City, Makram Ebeid St, Cairo', 'Seasonal asthma'),
                                ('Youssef Adel Hassan', 'Male', '1978-11-08', '01098765432', 'Maadi, Road 9, Cairo', 'Type 2 Diabetes'),
                                ('Mona Hany Soliman', 'Female', '1990-01-25', '01187654321', 'Heliopolis, El-Merghany St, Cairo', 'Routine checkup, healthy'),
                                ('Omar Sherif Mansour', 'Male', '2010-06-18', '01276543210', 'First Settlement, New Cairo', 'Childhood vaccinations current');
                            ";
                            using (var cmdSeed = new SqliteCommand(seedPatients, conn))
                            {
                                cmdSeed.ExecuteNonQuery();
                            }
                        }
                    }

                    // 6. Seed Appointments (relative to today so the queue and reports have data)
                    SeedAppointments(conn);
                }

                _isInitialized = true;
            }
        }

        private static void MigrateAppointmentsTable(SqliteConnection conn)
        {
            string tableSql;
            using (var cmd = new SqliteCommand(
                "SELECT sql FROM sqlite_master WHERE type='table' AND name='Appointments';", conn))
            {
                tableSql = cmd.ExecuteScalar() as string ?? string.Empty;
            }

            if (tableSql.Contains("In Consultation") && tableSql.Contains("QueueNumber"))
                return;

            // Microsoft.Data.Sqlite enables foreign keys by default. A table rebuild must run with them off
            // (the documented SQLite procedure); the PRAGMA has no effect inside a transaction, so set it first.
            using (var off = new SqliteCommand("PRAGMA foreign_keys = OFF;", conn)) off.ExecuteNonQuery();
            try
            {
                RebuildAppointmentsTable(conn);
            }
            finally
            {
                using (var on = new SqliteCommand("PRAGMA foreign_keys = ON;", conn)) on.ExecuteNonQuery();
            }
        }

        private static void RebuildAppointmentsTable(SqliteConnection conn)
        {
            using (var tx = conn.BeginTransaction())
            {
                string rebuild = @"
                    CREATE TABLE Appointments_new (
                        AppointmentID INTEGER PRIMARY KEY AUTOINCREMENT,
                        PatientID INTEGER NOT NULL REFERENCES Patients(PatientID),
                        DoctorID INTEGER NOT NULL REFERENCES Doctors(DoctorID),
                        AppointmentDate TEXT NOT NULL,
                        TimeSlot TEXT NOT NULL,
                        Status TEXT NOT NULL DEFAULT 'Scheduled' CHECK (Status IN ('Scheduled','Waiting','In Consultation','Completed','Cancelled')),
                        QueueNumber INTEGER NULL,
                        CheckInTime TEXT NULL,
                        Notes TEXT NULL,
                        CreatedAt TEXT NOT NULL DEFAULT (datetime('now','localtime'))
                    );
                    INSERT INTO Appointments_new (AppointmentID, PatientID, DoctorID, AppointmentDate, TimeSlot, Status, Notes, CreatedAt)
                        SELECT AppointmentID, PatientID, DoctorID, AppointmentDate, TimeSlot, Status, Notes, CreatedAt FROM Appointments;
                    DROP TABLE Appointments;
                    ALTER TABLE Appointments_new RENAME TO Appointments;";

                using (var cmd = new SqliteCommand(rebuild, conn, tx))
                {
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
            }
        }

        private static void SeedAppointments(SqliteConnection conn)
        {
            using (var cmdCheck = new SqliteCommand("SELECT COUNT(1) FROM Appointments;", conn))
            {
                if ((long)cmdCheck.ExecuteScalar() > 0) return;
            }

            // Map seeded names to their real IDs so the seed never depends on AUTOINCREMENT values.
            long Id(string table, string idCol, string name)
            {
                using (var cmd = new SqliteCommand(
                    $"SELECT {idCol} FROM {table} WHERE FullName = @n LIMIT 1;", conn))
                {
                    cmd.Parameters.AddWithValue("@n", name);
                    object r = cmd.ExecuteScalar();
                    return r == null || r == DBNull.Value ? 0 : (long)r;
                }
            }

            long dTarek = Id("Doctors", "DoctorID", "Dr. Tarek El-Gendy");
            long dHeba = Id("Doctors", "DoctorID", "Dr. Heba Abdelaziz");
            long dKarim = Id("Doctors", "DoctorID", "Dr. Karim El-Shazly");
            long dMariam = Id("Doctors", "DoctorID", "Dr. Mariam Farouk");
            long dHossam = Id("Doctors", "DoctorID", "Dr. Hossam Badawy");

            long pAhmed = Id("Patients", "PatientID", "Ahmed Mahmoud El-Sayed");
            long pNourhan = Id("Patients", "PatientID", "Nourhan Tarek Ibrahim");
            long pMohamed = Id("Patients", "PatientID", "Mohamed Abdelrahman Ali");
            long pSara = Id("Patients", "PatientID", "Sara Khaled Mostafa");
            long pYoussef = Id("Patients", "PatientID", "Youssef Adel Hassan");
            long pMona = Id("Patients", "PatientID", "Mona Hany Soliman");
            long pOmar = Id("Patients", "PatientID", "Omar Sherif Mansour");

            long[] all = { dTarek, dHeba, dKarim, dMariam, dHossam, pAhmed, pNourhan, pMohamed, pSara, pYoussef, pMona, pOmar };
            foreach (long v in all)
                if (v == 0) return; // seed doctors/patients were edited; skip demo appointments

            string D(int offset) => DateTime.Today.AddDays(offset).ToString("yyyy-MM-dd");

            var rows = new (long p, long d, string date, string slot, string status, string notes)[]
            {
                // Past visits (feed the Reports module)
                (pAhmed,   dTarek,  D(-20), "09:00 AM", "Completed", "Blood pressure follow-up"),
                (pYoussef, dHossam, D(-18), "10:00 AM", "Completed", "HbA1c review"),
                (pNourhan, dMariam, D(-15), "11:00 AM", "Completed", "Skin rash"),
                (pMohamed, dKarim,  D(-12), "01:00 PM", "Completed", "Knee pain after physiotherapy"),
                (pOmar,    dHeba,   D(-10), "09:30 AM", "Completed", "Vaccination schedule"),
                (pSara,    dHossam, D(-8),  "02:30 PM", "Cancelled", "Patient travelled to Alexandria"),
                (pMona,    dTarek,  D(-6),  "09:00 AM", "Completed", "Routine ECG"),
                (pAhmed,   dHossam, D(-4),  "04:00 PM", "Cancelled", "Rescheduled by patient"),
                (pMohamed, dKarim,  D(-2),  "10:00 AM", "Completed", "X-ray review"),
                // Today (feed the Waiting Queue)
                (pAhmed,   dTarek,  D(0),   "09:00 AM", "Scheduled", "Chest pain check"),
                (pNourhan, dHeba,   D(0),   "09:30 AM", "Scheduled", "Child fever (daughter)"),
                (pSara,    dHossam, D(0),   "10:00 AM", "Scheduled", "Asthma inhaler renewal"),
                (pYoussef, dHossam, D(0),   "11:00 AM", "Scheduled", "Diabetes follow-up"),
                (pMona,    dMariam, D(0),   "01:00 PM", "Scheduled", "Acne treatment"),
                // Upcoming
                (pOmar,    dHeba,   D(1),   "09:30 AM", "Scheduled", "Growth check"),
                (pMohamed, dKarim,  D(2),   "02:30 PM", "Scheduled", "Post-op review"),
            };

            using (var tx = conn.BeginTransaction())
            {
                foreach (var r in rows)
                {
                    using (var cmd = new SqliteCommand(
                        @"INSERT INTO Appointments (PatientID, DoctorID, AppointmentDate, TimeSlot, Status, Notes)
                          VALUES (@p, @d, @date, @slot, @status, @notes);", conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@p", r.p);
                        cmd.Parameters.AddWithValue("@d", r.d);
                        cmd.Parameters.AddWithValue("@date", r.date);
                        cmd.Parameters.AddWithValue("@slot", r.slot);
                        cmd.Parameters.AddWithValue("@status", r.status);
                        cmd.Parameters.AddWithValue("@notes", r.notes);
                        cmd.ExecuteNonQuery();
                    }
                }
                tx.Commit();
            }
        }

        public static SqliteConnection GetConnection()
        {
            InitializeDatabase();
            var conn = new SqliteConnection(ConnectionString);
            conn.Open();
            return conn;
        }

        public static bool TestConnection(out string errorMessage)
        {
            errorMessage = string.Empty;
            try
            {
                InitializeDatabase();
                using (var conn = new SqliteConnection(ConnectionString))
                {
                    conn.Open();
                    return conn.State == ConnectionState.Open;
                }
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                return false;
            }
        }

        /// <summary>
        /// Makes sure the demo logins work: admin / admin123 (Admin), receptionist / rec123 and
        /// reception / rec123 (Receptionist), doctor / doc123 and dr.tarek / doc123 (Doctor). Accounts still holding the old default password
        /// (password123) are moved to the documented one; other custom passwords are left alone.
        /// </summary>
        private static void EnsureDemoAccounts(SqliteConnection conn)
        {
            string hashAdmin  = HashPassword("admin123");
            string hashRec    = HashPassword("rec123");
            string hashOldDef = HashPassword("password123");
            string hashDoc    = HashPassword("doc123");

            const string sql = @"
                INSERT OR IGNORE INTO Users (Username, PasswordHash, Role) VALUES
                    ('admin',        @hashAdmin, 'Admin'),
                    ('receptionist', @hashRec,   'Receptionist'),
                    ('reception',    @hashRec,   'Receptionist'),
                    ('doctor',       @hashDoc,   'Doctor'),
                    ('dr.tarek',     @hashDoc,   'Doctor');

                UPDATE Users SET Role = 'Admin', IsActive = 1
                 WHERE LOWER(Username) = 'admin';
                UPDATE Users SET Role = 'Receptionist', IsActive = 1
                 WHERE LOWER(Username) IN ('receptionist', 'reception');
                UPDATE Users SET Role = 'Doctor', IsActive = 1
                 WHERE LOWER(Username) IN ('doctor', 'dr.tarek');

                UPDATE Users SET PasswordHash = @hashAdmin
                 WHERE LOWER(Username) = 'admin' AND PasswordHash = @hashOldDef;
                UPDATE Users SET PasswordHash = @hashRec
                 WHERE LOWER(Username) IN ('receptionist', 'reception') AND PasswordHash = @hashOldDef;";

            using (var cmd = new SqliteCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@hashAdmin", hashAdmin);
                cmd.Parameters.AddWithValue("@hashRec", hashRec);
                cmd.Parameters.AddWithValue("@hashDoc", hashDoc);
                cmd.Parameters.AddWithValue("@hashOldDef", hashOldDef);
                cmd.ExecuteNonQuery();
            }
        }

        public static string HashPassword(string plainText)
        {
            if (plainText == null) plainText = string.Empty;
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(plainText));
                StringBuilder sb = new StringBuilder();
                foreach (byte b in bytes)
                    sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        public static int ExecuteNonQuery(string sql, Action<SqliteCommand> paramSetup = null)
        {
            using (var conn = GetConnection())
            using (var cmd = new SqliteCommand(sql, conn))
            {
                paramSetup?.Invoke(cmd);
                return cmd.ExecuteNonQuery();
            }
        }

        public static object ExecuteScalar(string sql, Action<SqliteCommand> paramSetup = null)
        {
            using (var conn = GetConnection())
            using (var cmd = new SqliteCommand(sql, conn))
            {
                paramSetup?.Invoke(cmd);
                return cmd.ExecuteScalar();
            }
        }

        public static DataTable GetDataTable(string sql, Action<SqliteCommand> paramSetup = null)
        {
            DataTable dt = new DataTable();
            using (var conn = GetConnection())
            using (var cmd = new SqliteCommand(sql, conn))
            {
                paramSetup?.Invoke(cmd);
                using (var reader = cmd.ExecuteReader())
                {
                    dt.Load(reader);
                }
            }
            return dt;
        }
    }
}
