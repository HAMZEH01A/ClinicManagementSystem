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

        private static readonly System.Collections.Generic.Dictionary<string, (int calls, double ms)> Totals =
            new System.Collections.Generic.Dictionary<string, (int calls, double ms)>();

        /// <summary>Adds one timed call of a repeated helper (e.g. a layout pass) to a running total.</summary>
        [Conditional("PERF_TRACE")]
        public static void Add(string key, double ms)
        {
            lock (Gate)
            {
                Totals.TryGetValue(key, out var t);
                Totals[key] = (t.calls + 1, t.ms + ms);
            }
        }

        /// <summary>Writes the running totals since the last flush as marks, then resets them.</summary>
        [Conditional("PERF_TRACE")]
        public static void Flush(string context)
        {
            System.Collections.Generic.List<string> lines = new System.Collections.Generic.List<string>();
            lock (Gate)
            {
                foreach (var kv in Totals) lines.Add($"{context} total {kv.Key}: {kv.Value.calls} calls, {kv.Value.ms:F0} ms");
                Totals.Clear();
            }
            foreach (string l in lines) Mark(l);
        }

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
