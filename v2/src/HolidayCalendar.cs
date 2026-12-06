using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace WhaleGirl
{
    /// <summary>
    /// Reads holidays.txt next to the exe. One `YYYY-MM-DD 名称` per line marks a statutory
    /// holiday (DeepSeek bills off-peak the whole day); `work YYYY-MM-DD` marks a make-up
    /// working weekend. Without this file the badge would call a holiday afternoon "peak".
    /// </summary>
    internal static class HolidayCalendar
    {
        private static readonly Dictionary<string, string> Holidays = new Dictionary<string, string>();
        private static readonly HashSet<string> Workdays = new HashSet<string>();
        private static DateTime _stamp = DateTime.MinValue;
        private static string _path = string.Empty;

        internal static string FilePath()
        {
            return Path.Combine(AppPaths.Directory, "holidays.txt");
        }

        private static void ReloadIfNeeded()
        {
            string path = FilePath();
            DateTime stamp;
            try
            {
                stamp = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
            }
            catch (Exception)
            {
                return;
            }
            if (stamp == _stamp && path == _path)
            {
                return;
            }
            _stamp = stamp;
            _path = path;
            Holidays.Clear();
            Workdays.Clear();

            if (stamp == DateTime.MinValue)
            {
                return;
            }

            foreach (string raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";"))
                {
                    continue;
                }

                bool workday = false;
                if (line.StartsWith("work ", StringComparison.OrdinalIgnoreCase))
                {
                    workday = true;
                    line = line.Substring(5).Trim();
                }

                string date = line.Split(' ')[0];
                DateTime parsed;
                if (!DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out parsed))
                {
                    continue;
                }

                string key = parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                if (workday)
                {
                    Workdays.Add(key);
                }
                else
                {
                    Holidays[key] = line.Length > 10 ? line.Substring(10).Trim() : string.Empty;
                }
            }
        }

        public static bool IsHoliday(DateTime day)
        {
            ReloadIfNeeded();
            return Holidays.ContainsKey(day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        public static string NameOf(DateTime day)
        {
            ReloadIfNeeded();
            return Holidays.ContainsKey(day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
                ? Holidays[day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)]
                : string.Empty;
        }

        /// <summary>Weekends and statutory holidays both bill at off-peak all day.</summary>
        public static bool IsOffPeakDay(DateTime day)
        {
            ReloadIfNeeded();
            string key = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (Workdays.Contains(key))
            {
                return false;
            }
            if (Holidays.ContainsKey(key))
            {
                return true;
            }
            return day.DayOfWeek == DayOfWeek.Saturday || day.DayOfWeek == DayOfWeek.Sunday;
        }
    }
}
