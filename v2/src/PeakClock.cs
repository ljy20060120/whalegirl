using System;
using System.Globalization;

namespace WhaleGirl
{
    /// <summary>
    /// DeepSeek bills peak prices on working days 09:00-12:00 and 14:00-18:00 Beijing time
    /// and half price everywhere else, including all day on weekends and public holidays.
    /// Weekend/holiday knowledge comes from HolidayCalendar (holidays.txt).
    /// </summary>
    internal static class PeakClock
    {
        private static readonly int[] Hours = { 9, 12, 14, 18 };

        public static bool IsPeak(DateTime when)
        {
            if (HolidayCalendar.IsOffPeakDay(when))
            {
                return false;
            }
            int hour = when.Hour;
            return (hour >= 9 && hour < 12) || (hour >= 14 && hour < 18);
        }

        /// <summary>Next instant the price bracket flips, scanned up to a week ahead.</summary>
        public static DateTime NextChange(DateTime now)
        {
            for (int day = 0; day <= 7; day++)
            {
                DateTime candidate = now.Date.AddDays(day);
                if (HolidayCalendar.IsOffPeakDay(candidate))
                {
                    continue;
                }
                foreach (int hour in Hours)
                {
                    DateTime moment = candidate.AddHours(hour);
                    if (moment > now)
                    {
                        return moment;
                    }
                }
            }
            return now.AddHours(24);
        }

        public static string Countdown(DateTime now)
        {
            TimeSpan span = NextChange(now) - now;
            int hours = (int)span.TotalHours;
            int minutes = span.Minutes;
            if (hours > 0)
            {
                return hours + " 小时 " + minutes + " 分钟后";
            }
            return Math.Max(1, minutes) + " 分钟后";
        }

        public static string Describe(DateTime now)
        {
            string holiday = HolidayCalendar.NameOf(now);
            if (IsPeak(now))
            {
                return "高峰计价 · " + Countdown(now) + "进入空闲（半价）";
            }
            if (holiday.Length > 0)
            {
                return holiday + " 全天按空闲（半价）· " + Countdown(now) + "进入高峰";
            }
            return "空闲计价（半价）· " + Countdown(now) + "进入高峰";
        }

        public static string ShortLabel(DateTime now)
        {
            return IsPeak(now) ? "高峰" : "空闲";
        }
    }
}
