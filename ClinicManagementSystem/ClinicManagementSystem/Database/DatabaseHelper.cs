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
        private static string _resolvedServer;
        private static bool _isInitialized = false;
        private static readonly object _initLock = new object();

        // ── Task 1: Automatic SQL Server Instance Discovery ───────────────────
        /// <summary>
        /// Probes candidate local SQL Server instances in priority order using a fast
        /// connection timeout (Connect Timeout=3) and caches the first working server.
        /// </summary>
        public static string GetWorkingServer()
        {
            if (!string.IsNullOrEmpty(_resolvedServer))
                return _resolvedServer;

            string[] candidates = new[]
            {
                @"(localdb)\MSSQLLocalDB",
                @".\SQLEXPRESS",
                "localhost",
                ".",
                @"(localdb)\ProjectModels"
            };

            foreach (string server in candidates)
            {
                string testConnStr = $"Server={server};Database=master;Integrated Security=True;TrustServerCertificate=True;Connect Timeout=3;";
                try
                {
                    using var conn = new SqlConnection(testConnStr);
                    conn.Open();
                    _resolvedServer = server;
                    return _resolvedServer;
                }
                catch
                {
                    // Try next candidate server
                }
            }

            // Fallback default if none responded yet
            _resolvedServer = @"(localdb)\MSSQLLocalDB";
            return _resolvedServer;
        }

        /// <summary>Connection string to the master database on the active instance.</summary>
        public static string MasterConnectionString =>
            $"Server={GetWorkingServer()};Database=master;Integrated Security=True;TrustServerCertificate=True;";

        /// <summary>Connection string to the ClinicManagementDB database on the active instance.</summary>
        public static string ConnectionString =>
            $"Server={GetWorkingServer()};Database=ClinicManagementDB;Integrated Security=True;TrustServerCertificate=True;";

        /// <summary>Convenience alias used across the application.</summary>
        public static string ConnString => ConnectionString;

        /// <summary>Resets the cached server name (useful if SQL service was started after launch).</summary>
        public static void ResetResolvedServer() => _resolvedServer = null;

        // ── Database Initialization ───────────────────────────────────────────
        public static bool InitializeDatabase()
        {
            if (_isInitialized) return true;
            lock (_initLock)
            {
                if (_isInitialized) return true;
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
                    return "Unable to connect to SQL Server LocalDB. Please ensure LocalDB is running.";
                default:
                    return ex.Message;
            }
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
