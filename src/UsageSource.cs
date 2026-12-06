using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace WhaleGirl
{
    internal static class Sqlite3Native
    {
        private const string Dll = "winsqlite3.dll";

        internal const int OpenReadOnly = 0x00000001;
        internal const int Row = 100;
        internal const int Done = 101;

        internal const int TypeInteger = 1;
        internal const int TypeFloat = 2;
        internal const int TypeText = 3;
        internal const int TypeBlob = 4;
        internal const int TypeNull = 5;

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_open_v2(byte[] filename, out IntPtr db, int flags, IntPtr vfs);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_close(IntPtr db);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_busy_timeout(IntPtr db, int ms);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int numBytes, out IntPtr stmt, IntPtr tail);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_step(IntPtr stmt);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_finalize(IntPtr stmt);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_column_count(IntPtr stmt);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_column_type(IntPtr stmt, int col);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern long sqlite3_column_int64(IntPtr stmt, int col);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern double sqlite3_column_double(IntPtr stmt, int col);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern IntPtr sqlite3_column_text(IntPtr stmt, int col);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_column_bytes(IntPtr stmt, int col);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern IntPtr sqlite3_errmsg(IntPtr db);
    }

    /// <summary>Minimal read-only SQLite reader built on the winsqlite3.dll that ships with Windows.</summary>
    internal sealed class Db : IDisposable
    {
        private IntPtr _handle = IntPtr.Zero;

        public static Db OpenReadOnly(string path)
        {
            if (!File.Exists(path))
            {
                throw new FileNotFoundException("database not found: " + path, path);
            }

            Db db = new Db();
            byte[] name = Encoding.UTF8.GetBytes(path + "\0");
            IntPtr handle;
            int rc = Sqlite3Native.sqlite3_open_v2(name, out handle, Sqlite3Native.OpenReadOnly, IntPtr.Zero);
            if (rc != 0)
            {
                if (handle != IntPtr.Zero)
                {
                    Sqlite3Native.sqlite3_close(handle);
                }
                throw new IOException("sqlite open failed (rc=" + rc + ")");
            }
            db._handle = handle;
            Sqlite3Native.sqlite3_busy_timeout(handle, 500);
            return db;
        }

        public List<object[]> Query(string sql)
        {
            List<object[]> rows = new List<object[]>();
            byte[] bytes = Encoding.UTF8.GetBytes(sql + "\0");
            IntPtr stmt;
            int rc = Sqlite3Native.sqlite3_prepare_v2(_handle, bytes, bytes.Length, out stmt, IntPtr.Zero);
            if (rc != 0)
            {
                throw new IOException("sqlite prepare failed (rc=" + rc + "): " +
                                      Marshal.PtrToStringAnsi(Sqlite3Native.sqlite3_errmsg(_handle)));
            }

            try
            {
                int cols = Sqlite3Native.sqlite3_column_count(stmt);
                while (true)
                {
                    int step = Sqlite3Native.sqlite3_step(stmt);
                    if (step == Sqlite3Native.Done)
                    {
                        break;
                    }
                    if (step != Sqlite3Native.Row)
                    {
                        // 5 = SQLITE_BUSY: cc-switch was mid-write. Surface it rather than
                        // silently returning an empty, and therefore wrong, result set.
                        throw new IOException("sqlite step failed (rc=" + step + ")");
                    }
                    object[] row = new object[cols];
                    for (int i = 0; i < cols; i++)
                    {
                        row[i] = ReadValue(stmt, i);
                    }
                    rows.Add(row);
                }
            }
            finally
            {
                Sqlite3Native.sqlite3_finalize(stmt);
            }
            return rows;
        }

        public object Scalar(string sql)
        {
            List<object[]> rows = Query(sql);
            if (rows.Count == 0 || rows[0].Length == 0)
            {
                return null;
            }
            return rows[0][0];
        }

        private static object ReadValue(IntPtr stmt, int col)
        {
            switch (Sqlite3Native.sqlite3_column_type(stmt, col))
            {
                case Sqlite3Native.TypeInteger:
                    return Sqlite3Native.sqlite3_column_int64(stmt, col);
                case Sqlite3Native.TypeFloat:
                    return Sqlite3Native.sqlite3_column_double(stmt, col);
                case Sqlite3Native.TypeText:
                    return ReadText(stmt, col);
                case Sqlite3Native.TypeBlob:
                    int len = Sqlite3Native.sqlite3_column_bytes(stmt, col);
                    byte[] blob = new byte[len];
                    Marshal.Copy(Sqlite3Native.sqlite3_column_text(stmt, col), blob, 0, len);
                    return blob;
                default:
                    return null;
            }
        }

        private static string ReadText(IntPtr stmt, int col)
        {
            IntPtr ptr = Sqlite3Native.sqlite3_column_text(stmt, col);
            if (ptr == IntPtr.Zero)
            {
                return null;
            }
            int len = Sqlite3Native.sqlite3_column_bytes(stmt, col);
            if (len <= 0)
            {
                return string.Empty;
            }
            byte[] buffer = new byte[len];
            Marshal.Copy(ptr, buffer, 0, len);
            return Encoding.UTF8.GetString(buffer);
        }

        public void Dispose()
        {
            if (_handle != IntPtr.Zero)
            {
                Sqlite3Native.sqlite3_close(_handle);
                _handle = IntPtr.Zero;
            }
        }
    }

    internal sealed class UsageSnapshot
    {
        public bool Ok;
        public string Error = string.Empty;
        public string DbPath = string.Empty;
        public string ProviderName = string.Empty;
        public string Model = string.Empty;

        public long TodayRequests;
        public long TodayInput;
        public long TodayOutput;
        public long TodayCacheRead;
        public double TodayCost;
        public long TodayFailures;

        public long MonthRequests;
        public double MonthCost;

        public long TotalRequests;
        public double TotalCost;

        public long LastUnix;
        public string LastModel = string.Empty;
        public double LastCost;
        public int LastStatus;

        public double[] WeekCost = new double[7];
        public DateTime[] WeekDay = new DateTime[7];
    }

    /// <summary>Reads the cc-switch usage ledger (proxy_request_logs) that its local proxy writes.</summary>
    internal static class UsageSource
    {
        private static readonly Regex ModelPattern =
            new Regex("model\\s*=\\s*\\\\*\"([^\"\\\\]+)\\\\*\"", RegexOptions.Compiled);

        public static string DefaultDbPath()
        {
            string profile = Environment.GetEnvironmentVariable("USERPROFILE");
            if (string.IsNullOrEmpty(profile))
            {
                profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            }
            return Path.Combine(Path.Combine(profile, ".cc-switch"), "cc-switch.db");
        }

        public static UsageSnapshot Load(string dbPath)
        {
            UsageSnapshot snap = new UsageSnapshot();
            snap.DbPath = dbPath;

            try
            {
                using (Db db = Db.OpenReadOnly(dbPath))
                {
                    string mod = ZoneModifier();
                    DateTime now = DateTime.Now;
                    string today = now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    string month = now.ToString("yyyy-MM", CultureInfo.InvariantCulture);

                    object[] todayRow = db.Query(
                        "select count(*), coalesce(sum(input_tokens),0), coalesce(sum(output_tokens),0)," +
                        " coalesce(sum(cache_read_tokens),0), coalesce(sum(cast(total_cost_usd as real)),0)," +
                        " coalesce(sum(case when status_code >= 400 then 1 else 0 end),0)" +
                        " from proxy_request_logs" +
                        " where date(created_at,'unixepoch'," + mod + ") = '" + today + "'")[0];

                    snap.TodayRequests = ToLong(todayRow[0]);
                    snap.TodayInput = ToLong(todayRow[1]);
                    snap.TodayOutput = ToLong(todayRow[2]);
                    snap.TodayCacheRead = ToLong(todayRow[3]);
                    snap.TodayCost = ToDouble(todayRow[4]);
                    snap.TodayFailures = ToLong(todayRow[5]);

                    object[] monthRow = db.Query(
                        "select count(*), coalesce(sum(cast(total_cost_usd as real)),0)" +
                        " from proxy_request_logs" +
                        " where strftime('%Y-%m', created_at,'unixepoch'," + mod + ") = '" + month + "'")[0];
                    snap.MonthRequests = ToLong(monthRow[0]);
                    snap.MonthCost = ToDouble(monthRow[1]);

                    object[] totalRow = db.Query(
                        "select count(*), coalesce(sum(cast(total_cost_usd as real)),0)" +
                        " from proxy_request_logs")[0];
                    snap.TotalRequests = ToLong(totalRow[0]);
                    snap.TotalCost = ToDouble(totalRow[1]);

                    List<object[]> last = db.Query(
                        "select created_at, model, coalesce(cast(total_cost_usd as real),0), status_code" +
                        " from proxy_request_logs order by created_at desc limit 1");
                    if (last.Count > 0)
                    {
                        snap.LastUnix = ToLong(last[0][0]);
                        snap.LastModel = ToStringValue(last[0][1]);
                        snap.LastCost = ToDouble(last[0][2]);
                        snap.LastStatus = (int)ToLong(last[0][3]);
                    }

                    DateTime firstDay = now.Date.AddDays(-6);
                    long cutoff = new DateTimeOffset(firstDay, DateTimeOffset.Now.Offset).ToUnixTimeSeconds();
                    Dictionary<string, double> byDay = new Dictionary<string, double>();
                    foreach (object[] row in db.Query(
                        "select date(created_at,'unixepoch'," + mod + ") d," +
                        " coalesce(sum(cast(total_cost_usd as real)),0)" +
                        " from proxy_request_logs where created_at >= " +
                        cutoff.ToString(CultureInfo.InvariantCulture) +
                        " group by d"))
                    {
                        byDay[ToStringValue(row[0])] = ToDouble(row[1]);
                    }
                    for (int i = 0; i < 7; i++)
                    {
                        DateTime day = firstDay.AddDays(i);
                        snap.WeekDay[i] = day;
                        string key = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                        snap.WeekCost[i] = byDay.ContainsKey(key) ? byDay[key] : 0.0;
                    }

                    List<object[]> provider = db.Query(
                        "select name, settings_config from providers where is_current = 1" +
                        " order by (app_type = 'codex') desc limit 1");
                    if (provider.Count > 0)
                    {
                        snap.ProviderName = ToStringValue(provider[0][0]);
                        Match match = ModelPattern.Match(ToStringValue(provider[0][1]));
                        if (match.Success)
                        {
                            snap.Model = match.Groups[1].Value;
                        }
                    }
                    if (snap.Model.Length == 0)
                    {
                        snap.Model = snap.LastModel;
                    }
                }

                snap.Ok = true;
            }
            catch (Exception ex)
            {
                snap.Ok = false;
                snap.Error = ex.Message;
            }

            return snap;
        }

        private static string ZoneModifier()
        {
            TimeSpan offset = DateTimeOffset.Now.Offset;
            string sign = offset < TimeSpan.Zero ? "-" : "+";
            return "'" + sign + Math.Abs(offset.Hours).ToString("00") + ":" +
                   Math.Abs(offset.Minutes).ToString("00") + "'";
        }

        public static long ToLong(object value)
        {
            if (value == null)
            {
                return 0;
            }
            if (value is long)
            {
                return (long)value;
            }
            if (value is double)
            {
                return (long)Math.Round((double)value);
            }
            long parsed;
            return long.TryParse(value.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out parsed)
                ? parsed
                : 0;
        }

        public static double ToDouble(object value)
        {
            if (value == null)
            {
                return 0.0;
            }
            if (value is double)
            {
                return (double)value;
            }
            if (value is long)
            {
                return (long)value;
            }
            double parsed;
            return double.TryParse(value.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out parsed)
                ? parsed
                : 0.0;
        }

        public static string ToStringValue(object value)
        {
            return value == null ? string.Empty : value.ToString();
        }
    }
}
