using System;
using System.Diagnostics;
using System.IO;

namespace ClinicManagementSystem.UI
{
    /// <summary>
    /// Timing marks for measuring how long module switching takes (constructor, theming, data load,
    /// first paint). Calls compile away entirely unless the build defines PERF_TRACE
    /// (dotnet build -p:PerfTrace=true), so normal Debug/Release builds are unaffected.
    /// Output goes to the file named by the CLINIC_PERF_LOG environment variable, and to Debug output.
    /// </summary>
    internal static class PerfLog
    {
        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        private static readonly object Gate = new object();

        [Conditional("PERF_TRACE")]
        public static void Mark(string what)
        {
            string line = $"{Clock.Elapsed.TotalMilliseconds:F1}\t{what}";
            Debug.WriteLine("[perf] " + line);
            string path = Environment.GetEnvironmentVariable("CLINIC_PERF_LOG");
            if (string.IsNullOrEmpty(path)) return;
            lock (Gate)
            {
                try { File.AppendAllText(path, line + Environment.NewLine); }
                catch (IOException ex) { Debug.WriteLine("[perf] log write failed: " + ex.Message); }
            }
        }
    }
}
