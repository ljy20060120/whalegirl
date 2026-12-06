using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace WhaleGirl
{
    /// <summary>
    /// CSV export of the cc-switch ledger. Reads straight from the database (read-only) so
    /// the file matches what the panel shows, and writes next to the exe in exports\.
    /// </summary>
    internal static class UsageExport
    {
        public static string ExportDirectory()
        {
            return Path.Combine(AppPaths.Directory, "exports");
        }

        public static string Csv(string dbPath, int days, out int rows)
        {
            rows = 0;
            DateTime first = DateTime.Today.AddDays(-(Math.Max(1, days) - 1));
            long cutoff = new DateTimeOffset(first, DateTimeOffset.Now.Offset).ToUnixTimeSeconds();

            List<object[]> data;
            using (Db db = Db.OpenReadOnly(dbPath))
            {
                data = db.Query(
                    "select l.created_at, coalesce(l.app_type,''), coalesce(p.name,'')," +
                    " coalesce(l.model,''), coalesce(l.input_tokens,0), coalesce(l.output_tokens,0)," +
                    " coalesce(l.cache_read_tokens,0), coalesce(l.cache_creation_tokens,0)," +
                    " coalesce(l.total_cost_usd,'0'), coalesce(l.status_code,0)," +
                    " coalesce(l.latency_ms,0), coalesce(l.first_token_ms,0)," +
                    " coalesce(l.data_source,''), coalesce(l.session_id,'')" +
                    " from proxy_request_logs l left join providers p on p.id = l.provider_id" +
                    " where l.created_at >= " + cutoff.ToString(CultureInfo.InvariantCulture) +
                    " order by l.created_at");
            }

            Directory.CreateDirectory(ExportDirectory());
            string path = Path.Combine(ExportDirectory(),
                "DeepSeek用量_" + DateTime.Now.ToString("yyyyMMdd_HHmm", CultureInfo.InvariantCulture) + ".csv");

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# DeepSeek 鲸鱼娘 · 用量导出（cc-switch 账本，只读）");
            sb.AppendLine("# 生成时间," + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) +
                          ",范围=" + first.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " 起," +
                          "行数=" + data.Count);
            sb.AppendLine("时间,应用,供应商,模型,输入tokens,输出tokens,缓存读取,缓存创建,费用USD,状态码,延迟ms,首字ms,数据源,会话");
            foreach (object[] row in data)
            {
                DateTime when = DateTimeOffset.FromUnixTimeSeconds(UsageSource.ToLong(row[0]))
                    .ToLocalTime().DateTime;
                sb.Append(when.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append(',');
                sb.Append(Escape(UsageSource.ToStringValue(row[1]))).Append(',');
                sb.Append(Escape(UsageSource.ToStringValue(row[2]))).Append(',');
                sb.Append(Escape(UsageSource.ToStringValue(row[3]))).Append(',');
                sb.Append(UsageSource.ToLong(row[4])).Append(',');
                sb.Append(UsageSource.ToLong(row[5])).Append(',');
                sb.Append(UsageSource.ToLong(row[6])).Append(',');
                sb.Append(UsageSource.ToLong(row[7])).Append(',');
                sb.Append(UsageSource.ToDouble(row[8]).ToString("F6", CultureInfo.InvariantCulture)).Append(',');
                sb.Append(UsageSource.ToLong(row[9])).Append(',');
                sb.Append(UsageSource.ToLong(row[10])).Append(',');
                sb.Append(UsageSource.ToLong(row[11])).Append(',');
                sb.Append(Escape(UsageSource.ToStringValue(row[12]))).Append(',');
                sb.Append(Escape(UsageSource.ToStringValue(row[13])));
                sb.AppendLine();
            }

            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
            rows = data.Count;
            return path;
        }

        private static string Escape(string value)
        {
            if (value == null)
            {
                return string.Empty;
            }
            if (value.IndexOf(',') < 0 && value.IndexOf('"') < 0 &&
                value.IndexOf('\n') < 0 && value.IndexOf('\r') < 0)
            {
                return value;
            }
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
    }
}
