using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace WhaleGirl
{
    /// <summary>Console probe: verifies the usage reader against the real cc-switch database.</summary>
    internal static class DbCheck
    {
        private static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            // tools\DbCheck.exe should export beside config.ini, not inside tools\
            string exeDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
            if (Path.GetFileName(exeDir) == "tools")
            {
                AppPaths.Root = Path.GetDirectoryName(exeDir);
            }

            string path = args.Length > 0 && args[0].Length > 0
                ? args[0]
                : UsageSource.DefaultDbPath();

            // optional second argument replays a past day, e.g. DbCheck.exe "" 2026-11-11
            DateTime asOf = DateTime.Now;
            if (args.Length > 1 && args[1].Length > 0)
            {
                DateTime parsed;
                if (DateTime.TryParseExact(args[1], "yyyy-MM-dd", CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out parsed))
                {
                    asOf = parsed.AddDays(1).AddSeconds(-1);
                }
            }
            UsageSnapshot snap = UsageSource.LoadFor(path, asOf);

            Console.WriteLine("db      : " + path);
            Console.WriteLine("ok      : " + snap.Ok + (snap.Ok ? "" : "  error=" + snap.Error));
            if (!snap.Ok)
            {
                return 1;
            }

            Console.WriteLine("provider: " + snap.ProviderName + "  model=" + snap.Model +
                              "  source=" + snap.SourceLabel);
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "today   : n={0} in={1} out={2} cache={3} cost={4:F5} failed={5}",
                snap.TodayRequests, snap.TodayInput, snap.TodayOutput, snap.TodayCacheRead,
                snap.TodayCost, snap.TodayFailures));
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "latency : avg={0} first-token={1} sessions={2} cache-hit={3:0.0}%",
                snap.AvgLatencyText, snap.FirstTokenText, snap.TodaySessions, snap.CacheHitPercent));
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "peak    : peak={0:F5}/{1}n  off={2:F5}/{3}n  all-off-peak-saving={4:F5}",
                snap.PeakCostToday, snap.PeakRequestsToday, snap.OffPeakCostToday,
                snap.OffPeakRequestsToday, snap.PeakCostToday / 2));
            foreach (SessionRow session in snap.TopSessions)
            {
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "session : {0} n={1} cost={2:F5} avg={3}ms", session.ShortId,
                    session.Requests, session.Cost, (long)session.AvgLatencyMs));
            }
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "month   : n={0} cost={1:F5}", snap.MonthRequests, snap.MonthCost));
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "total   : n={0} cost={1:F5}", snap.TotalRequests, snap.TotalCost));
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "last    : {0:yyyy-MM-dd HH:mm} {1} cost={2:F5} http={3}",
                DateTimeOffset.FromUnixTimeSeconds(snap.LastUnix).ToLocalTime().DateTime,
                snap.LastModel, snap.LastCost, snap.LastStatus));
            if (args.Length > 0 &&
                string.Join(" ", args).IndexOf("export", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                int rows;
                string file = UsageExport.Csv(path, 14, out rows);
                Console.WriteLine("export  : " + rows + " rows -> " + file);
            }
            Console.Write("week    : ");
            for (int i = 0; i < 7; i++)
            {
                Console.Write(snap.WeekDay[i].ToString("MM-dd") + "=" +
                              snap.WeekCost[i].ToString("F5", CultureInfo.InvariantCulture) + " ");
            }
            Console.WriteLine();
            return 0;
        }
    }
}
