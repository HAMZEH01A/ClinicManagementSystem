using System;
using System.Data;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace ClinicServer
{
    /// <summary>Today's queue numbers, as answered to QUEUE_STATUS.</summary>
    internal sealed class QueueStatus
    {
        public DateTime Date { get; set; }
        public int Waiting { get; set; }
        public int InConsultation { get; set; }
        public int Completed { get; set; }
    }

    /// <summary>
    /// Reads the clinic database (the same ClinicManagementDB the main app creates) with ADO.NET.
    /// The SQL Server instance is found the same way as the main app's DatabaseHelper: LocalDB first,
    /// then .\SQLEXPRESS, localhost, "." and (localdb)\ProjectModels. Everything is async, so the
    /// server's network tasks never block a thread while SQL Server answers.
    /// Read-only: the server never changes clinic data.
    /// </summary>
    internal sealed class QueueStatusRepository
    {
        private const string DatabaseName = "ClinicManagementDB";
        private static readonly string[] Candidates =
            { @"(localdb)\MSSQLLocalDB", @".\SQLEXPRESS", "localhost", ".", @"(localdb)\ProjectModels" };

        private readonly SemaphoreSlim _resolveLock = new SemaphoreSlim(1, 1);
        private volatile string _connectionString;

        /// <summary>Today's waiting / in-consultation / completed counts (one parameterized query).</summary>
        public async Task<QueueStatus> GetTodayAsync(CancellationToken ct)
        {
            string cs = await GetConnectionStringAsync(ct).ConfigureAwait(false);
            const string sql = @"
                SELECT ISNULL(SUM(CASE WHEN Status = 'Waiting'         THEN 1 ELSE 0 END), 0) AS Waiting,
                       ISNULL(SUM(CASE WHEN Status = 'In Consultation' THEN 1 ELSE 0 END), 0) AS InConsultation,
                       ISNULL(SUM(CASE WHEN Status = 'Completed'       THEN 1 ELSE 0 END), 0) AS Completed
                FROM   Appointments
                WHERE  AppointmentDate = @today;";

            DateTime today = DateTime.Today;
            try
            {
                using (var conn = new SqlConnection(cs))
                {
                    await conn.OpenAsync(ct).ConfigureAwait(false);
                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.Add("@today", SqlDbType.Date).Value = today;
                        using (SqlDataReader r = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                        {
                            await r.ReadAsync(ct).ConfigureAwait(false);   // aggregates always return one row
                            return new QueueStatus
                            {
                                Date = today,
                                Waiting = r.GetInt32(0),
                                InConsultation = r.GetInt32(1),
                                Completed = r.GetInt32(2)
                            };
                        }
                    }
                }
            }
            catch (SqlException)
            {
                _connectionString = null;   // the instance may have stopped: look for it again next time
                throw;
            }
        }

        private async Task<string> GetConnectionStringAsync(CancellationToken ct)
        {
            string cached = _connectionString;
            if (cached != null) return cached;

            await _resolveLock.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                if (_connectionString != null) return _connectionString;
                foreach (string server in Candidates)
                {
                    string cs = $"Server={server};Database={DatabaseName};Integrated Security=True;" +
                                "TrustServerCertificate=True;Connect Timeout=5;";
                    try
                    {
                        using (var conn = new SqlConnection(cs))
                            await conn.OpenAsync(ct).ConfigureAwait(false);
                        return _connectionString = cs;
                    }
                    catch (SqlException ex)
                    {
                        Debug.WriteLine($"[QueueStatusRepository] {server}: {ex.Message}");
                    }
                }
                throw new InvalidOperationException(
                    $"The {DatabaseName} database was not found on any local SQL Server. Start the main app once to create it.");
            }
            finally
            {
                _resolveLock.Release();
            }
        }
    }
}
