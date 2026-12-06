using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace WhaleGirl
{
    /// <summary>
    /// Console self-test for the parts that can be checked without a desktop:
    /// the holiday/peak clock, the ledger reader, and the CSV export. Run it after every
    /// change — `tools\SelfTest.exe` returns 0 when everything passes.
    /// </summary>
    internal static class SelfTest
    {
        private static int _failed;

        private static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;

            // tools\SelfTest.exe must read holidays.txt beside config.ini, not inside tools\
            string exeDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
            AppPaths.Root = Path.GetFileName(exeDir) == "tools"
                ? Path.GetDirectoryName(exeDir)
                : exeDir;

            string dbPath = args.Length > 0 && args[0].Length > 0
                ? args[0]
                : UsageSource.DefaultDbPath();
            Console.WriteLine("db: " + dbPath);

            DateTime weekdayPeak = new DateTime(2026, 11, 11, 10, 0, 0);
            DateTime weekdayNoon = new DateTime(2026, 11, 11, 13, 0, 0);
            DateTime sunday = new DateTime(2026, 11, 8, 10, 0, 0);
            DateTime nationalDay = new DateTime(2026, 10, 1, 10, 0, 0);
            DateTime makeupSunday = new DateTime(2026, 9, 20, 10, 0, 0);
            DateTime makeupSaturday = new DateTime(2026, 10, 10, 15, 0, 0);

            Check("工作日 10:00 是高峰", PeakClock.IsPeak(weekdayPeak));
            Check("工作日 13:00 是空闲", !PeakClock.IsPeak(weekdayNoon));
            Check("周日 10:00 是空闲", !PeakClock.IsPeak(sunday));
            Check("国庆 10:00 全天空闲", !PeakClock.IsPeak(nationalDay));
            Check("国庆能在日历里查到名字", HolidayCalendar.NameOf(nationalDay) == "国庆");
            Check("9-20 调休周日按工作日计高峰", PeakClock.IsPeak(makeupSunday));
            Check("10-10 调休周六按工作日计高峰", PeakClock.IsPeak(makeupSaturday));
            Check("下一转折点晚于现在", PeakClock.NextChange(weekdayPeak) > weekdayPeak);

            UsageSnapshot snap = UsageSource.Load(dbPath);
            if (!snap.Ok)
            {
                Console.WriteLine("FAIL 读不到账本: " + snap.Error);
                _failed++;
            }
            else
            {
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "账本 total n={0} cost={1:F5} today n={2} cost={3:F5}",
                    snap.TotalRequests, snap.TotalCost, snap.TodayRequests, snap.TodayCost));
                Check("近 14 天固定 14 行", snap.RecentDays.Count == 14);
                Check("峰谷两段之和等于今日花费",
                    Math.Abs(snap.PeakCostToday + snap.OffPeakCostToday - snap.TodayCost) < 0.00001);
                Check("峰谷次数之和等于今日次数",
                    snap.PeakRequestsToday + snap.OffPeakRequestsToday == snap.TodayRequests);
                Check("会话榜最多 5 条", snap.TopSessions.Count <= 5);
                Check("缓存命中率在 0-100 之间",
                    snap.CacheHitPercent >= 0 && snap.CacheHitPercent <= 100);
            }

            string tempRoot = Path.Combine(Path.GetTempPath(), "whale-selftest");
            try
            {
                if (Directory.Exists(tempRoot))
                {
                    Directory.Delete(tempRoot, true);
                }
                Directory.CreateDirectory(tempRoot);
            }
            catch (Exception)
            {
            }
            AppPaths.Root = tempRoot;
            try
            {
                int rows;
                string file = UsageExport.Csv(dbPath, 14, out rows);
                Check("导出的文件存在", File.Exists(file));
                int lines = File.ReadAllLines(file).Length;
                Check("CSV 行数 = 数据行 + 3 行表头", lines == rows + 3);
                Console.WriteLine("csv: " + rows + " rows -> " + file);
            }
            catch (Exception ex)
            {
                Console.WriteLine("FAIL 导出异常: " + ex.Message);
                _failed++;
            }
            finally
            {
                AppPaths.Root = string.Empty;
            }

            Console.WriteLine(_failed == 0 ? "SELFTEST OK" : "SELFTEST FAILED: " + _failed);
            return _failed == 0 ? 0 : 1;
        }

        private static void Check(string name, bool ok)
        {
            Console.WriteLine((ok ? "ok   " : "FAIL ") + name);
            if (!ok)
            {
                _failed++;
            }
        }
    }
}
