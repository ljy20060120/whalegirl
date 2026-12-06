using System;
using System.Globalization;
using System.Text;

namespace WhaleGirl
{
    /// <summary>Console probe: verifies the usage reader against the real cc-switch database.</summary>
    internal static class DbCheck
    {
        private static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            string path = args.Length > 0 ? args[0] : UsageSource.DefaultDbPath();
            UsageSnapshot snap = UsageSource.Load(path);

            Console.WriteLine("db      : " + path);
            Console.WriteLine("ok      : " + snap.Ok + (snap.Ok ? "" : "  error=" + snap.Error));
            if (!snap.Ok)
            {
                return 1;
            }

            Console.WriteLine("provider: " + snap.ProviderName + "  model=" + snap.Model);
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "today   : n={0} in={1} out={2} cache={3} cost={4:F5} failed={5}",
                snap.TodayRequests, snap.TodayInput, snap.TodayOutput, snap.TodayCacheRead,
                snap.TodayCost, snap.TodayFailures));
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "month   : n={0} cost={1:F5}", snap.MonthRequests, snap.MonthCost));
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "total   : n={0} cost={1:F5}", snap.TotalRequests, snap.TotalCost));
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "last    : {0:yyyy-MM-dd HH:mm} {1} cost={2:F5} http={3}",
                DateTimeOffset.FromUnixTimeSeconds(snap.LastUnix).ToLocalTime().DateTime,
                snap.LastModel, snap.LastCost, snap.LastStatus));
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
