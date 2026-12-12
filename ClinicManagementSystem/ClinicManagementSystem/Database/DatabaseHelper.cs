using System;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.SqlClient;

namespace ClinicManagementSystem.Database
{
    /// <summary>
    /// Centralized database helper powered by SQL Server (LocalDB / SQLEXPRESS / localhost).
    /// Automatically discovers the active SQL Server instance on the machine.
    /// </summary>
    public static class DatabaseHelper
    {
        // ── Names used everywhere (single place to change them) ───────────────
        /// <summary>LocalDB instance the app starts and connects to first.</summary>
        internal static string LocalDbInstance = "MSSQLLocalDB";

        /// <summary>Name of the application database.</summary>
        internal static string DatabaseName = "ClinicManagementDB";

        /// <summary>LocalDB server address, e.g. (localdb)\MSSQLLocalDB.</summary>
        public static string LocalDbServer => @"(localdb)\" + LocalDbInstance;

        private const int LocalDbProbeAttempts = 5;     // a just-started LocalDB can need a few seconds
        private static readonly TimeSpan LocalDbProbeDelay = TimeSpan.FromSeconds(1);

        private static string _resolvedServer;
        private static bool _isInitialized = false;
        private static bool _initAttempted = false;
        private static readonly object _initLock = new object();

        // ── Automatic SQL Server Instance Discovery ───────────────────────────
        /// <summary>
        /// Finds a working SQL Server and caches it. LocalDB is probed up to 5 times (1 s apart)
        /// because it may still be starting; then .\SQLEXPRESS, localhost, "." and
        /// (localdb)\ProjectModels are each tried once with a short timeout.
        /// </summary>
        public static string GetWorkingServer()
        {
            if (!string.IsNullOrEmpty(_resolvedServer))
                return _resolvedServer;

            for (int attempt = 1; attempt <= LocalDbProbeAttempts; attempt++)
            {
                if (CanConnect(LocalDbServer, timeoutSeconds: 5))
                    return _resolvedServer = LocalDbServer;
                // Thread.Sleep is acceptable here only because this method always runs on a worker thread:
                // the first call comes from FrmLogin's 'await Task.Run(InitializeDatabase)', and later calls
                // return the cached server at the top. It never runs on the UI thread before that.
                if (attempt < LocalDbProbeAttempts)
                    System.Threading.Thread.Sleep(LocalDbProbeDelay);
            }

            foreach (string server in new[] { @".\SQLEXPRESS", "localhost", ".", @"(localdb)\ProjectModels" })
            {
                if (CanConnect(server, timeoutSeconds: 3))
                    return _resolvedServer = server;
            }

            // Nothing answered: default to LocalDB; the caller shows the setup message when it fails.
            return _resolvedServer = LocalDbServer;
        }

        /// <summary>True if a connection to the server's master database can be opened.</summary>
        private static bool CanConnect(string server, int timeoutSeconds)
        {
            try
            {
                using var conn = new SqlConnection(
                    $"Server={server};Database=master;Integrated Security=True;TrustServerCertificate=True;Connect Timeout={timeoutSeconds};");
                conn.Open();
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[DatabaseHelper] {server} not reachable: {ex.Message}");
                return false;
            }
        }

        /// <summary>Connection string to the master database on the active instance.</summary>
        public static string MasterConnectionString =>
            $"Server={GetWorkingServer()};Database=master;Integrated Security=True;TrustServerCertificate=True;";

        /// <summary>Connection string to the application database on the active instance.</summary>
        public static string ConnectionString =>
            $"Server={GetWorkingServer()};Database={DatabaseName};Integrated Security=True;TrustServerCertificate=True;";

        /// <summary>Convenience alias used across the application.</summary>
        public static string ConnString => ConnectionString;

        /// <summary>
        /// Forgets the cached server AND the "already initialized" flag, so the next
        /// InitializeDatabase() call really probes and initializes again (used for a retry).
        /// </summary>
        public static void ResetResolvedServer()
        {
            lock (_initLock)
            {
                _resolvedServer = null;
                _initAttempted = false;
                _isInitialized = false;
            }
        }

        // ── Database Initialization ───────────────────────────────────────────

        /// <summary>
        /// Runs DatabaseInitializer once per application run and caches the result, so startup and
        /// the login screen never probe servers (or show the setup warning) twice.
        /// </summary>
        public static bool InitializeDatabase()   // blocking: call it with Task.Run, never on the UI thread
        {
            lock (_initLock)
            {
                if (_initAttempted) return _isInitialized;
                _initAttempted = true;
                _isInitialized = DatabaseInitializer.Initialize();
                return _isInitialized;
            }
        }

        // ── Password Hashing (SHA-256) ────────────────────────────────────────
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

        // ── ADO.NET Helpers (ExecuteNonQuery, ExecuteScalar, GetDataTable) ────
        public static int ExecuteNonQuery(string sql, Action<SqlCommand> paramSetup = null)
        {
            using (var conn = new SqlConnection(ConnectionString))
            {
                conn.Open();
                using (var cmd = new SqlCommand(sql, conn))
                {
                    paramSetup?.Invoke(cmd);
                    return cmd.ExecuteNonQuery();
                }
            }
        }

        public static object ExecuteScalar(string sql, Action<SqlCommand> paramSetup = null)
        {
            using (var conn = new SqlConnection(ConnectionString))
            {
                conn.Open();
                using (var cmd = new SqlCommand(sql, conn))
                {
                    paramSetup?.Invoke(cmd);
                    return cmd.ExecuteScalar();
                }
            }
        }

        /// <summary>
        /// Disconnected data access: fills a DataTable using SqlDataAdapter.
        /// </summary>
        public static DataTable GetDataTable(string sql, Action<SqlCommand> paramSetup = null)
        {
            DataTable dt = new DataTable();
            using (var conn = new SqlConnection(ConnectionString))
            {
                conn.Open();
                using (var cmd = new SqlCommand(sql, conn))
                {
                    paramSetup?.Invoke(cmd);
                    using (var adapter = new SqlDataAdapter(cmd))
                    {
                        adapter.Fill(dt);
                    }
                }
            }
            return dt;
        }

        // ── SqlException Translation ──────────────────────────────────────────
        public static string TranslateSqlException(SqlException ex)
        {
            switch (ex.Number)
            {
                case 2627:
                case 2601:
                    return "Duplicate record detected. This entry already exists.";
                case 547:
                    return "Cannot delete this record because it is linked to existing appointments.";
                case 2:
                case -1:
                case 53:
                case 4060:
                case -2:      // timeout
                    return "Unable to connect to SQL Server LocalDB. Please ensure LocalDB is running.";
                default:
                    // Severity 20+ = the connection itself failed (e.g. LocalDB instance errors with odd numbers).
                    return ex.Class >= 20
                        ? "Unable to connect to SQL Server LocalDB. Please ensure LocalDB is running."
                        : ex.Message;
            }
        }

        /// <summary>
        /// Text that is safe to show the user for any exception:
        ///   - SqlException                       -> translated (duplicate, FK, connection, ...)
        ///   - exception already translated by the DAL (it wraps the SqlException) -> its message
        ///   - anything else                      -> a general sentence; technical details go to Debug output
        /// </summary>
        public static string FriendlyMessage(Exception ex)
        {
            if (ex is SqlException sqlEx) return TranslateSqlException(sqlEx);
            if (ex.InnerException is SqlException) return ex.Message;

            System.Diagnostics.Debug.WriteLine("[Unexpected error] " + ex);
            return "An unexpected error occurred. Please try again, and restart the application if it keeps happening.";
        }

        public static bool TestConnection(out string errorMessage)
        {
            errorMessage = string.Empty;
            try
            {
                using (var conn = new SqlConnection(ConnectionString))
                {
                    conn.Open();
                    return conn.State == ConnectionState.Open;
                }
            }
            catch (SqlException ex)
            {
                errorMessage = TranslateSqlException(ex);
                return false;
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                return false;
            }
        }
    }
}
