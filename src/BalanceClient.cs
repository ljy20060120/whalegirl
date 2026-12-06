using System;
using System.Collections.Generic;
using System.Globalization;

namespace WhaleGirl
{
    internal sealed class BalanceInfo
    {
        public bool Ok;
        public string Error = string.Empty;
        public bool Available = true;
        public string Currency = string.Empty;
        public double Total;
        public double Granted;
        public double ToppedUp;
        public double LowThreshold = 5.0;

        public string Display
        {
            get
            {
                if (!Ok)
                {
                    return "—";
                }
                string symbol = Currency == "USD" ? "$" : (Currency == "CNY" ? "¥" : string.Empty);
                string number = Total.ToString(Math.Abs(Total) < 100 ? "F2" : "N2",
                    CultureInfo.InvariantCulture);
                if (symbol.Length > 0)
                {
                    return symbol + number;
                }
                return number + (Currency.Length > 0 ? " " + Currency : string.Empty);
            }
        }

        public bool Low
        {
            get { return Ok && Total < LowThreshold; }
        }
    }

    /// <summary>
    /// Reads the account balance. DeepSeek exposes /user/balance; OpenAI-compatible relays
    /// usually answer the /dashboard/billing pair instead, so both shapes are tried.
    /// </summary>
    internal static class BalanceClient
    {
        public static BalanceInfo Fetch(string baseUrl, string apiKey)
        {
            BalanceInfo info = new BalanceInfo();
            if (baseUrl.Length == 0 || apiKey.Length == 0)
            {
                info.Error = "缺少接口地址或 API Key";
                return info;
            }

            string root = baseUrl.TrimEnd('/');
            string error;
            string body = HttpJson.Get(root + "/user/balance", apiKey, out error);
            if (body != null && TryDeepSeek(body, info))
            {
                return info;
            }
            if (body == null)
            {
                info.Error = error;
            }

            body = HttpJson.Get(root + "/v1/dashboard/billing/subscription", apiKey, out error);
            double limit;
            if (body != null && TryLimit(body, out limit))
            {
                string usageBody = HttpJson.Get(root + "/v1/dashboard/billing/usage", apiKey, out error);
                if (usageBody != null)
                {
                    info.Ok = true;
                    info.Available = true;
                    info.Currency = "USD";
                    info.Total = limit - Usage(usageBody) / 100.0;
                    info.Error = string.Empty;
                    return info;
                }
                info.Error = error;
            }
            else if (body == null && info.Error.Length == 0)
            {
                info.Error = error;
            }

            if (info.Ok)
            {
                return info;
            }
            if (info.Error.Length == 0)
            {
                info.Error = "接口没有返回可识别的余额字段";
            }
            return info;
        }

        private static bool TryDeepSeek(string body, BalanceInfo info)
        {
            try
            {
                Dictionary<string, object> root = HttpJson.Parse(body);
                object listNode;
                if (!root.TryGetValue("balance_infos", out listNode))
                {
                    return false;
                }
                object[] list = listNode as object[];
                if (list == null || list.Length == 0)
                {
                    return false;
                }
                Dictionary<string, object> first = list[0] as Dictionary<string, object>;
                if (first == null)
                {
                    return false;
                }

                info.Ok = true;
                info.Error = string.Empty;
                info.Currency = HttpJson.Text(first, "currency");
                info.Total = HttpJson.Number(first, "total_balance");
                info.Granted = HttpJson.Number(first, "granted_balance");
                info.ToppedUp = HttpJson.Number(first, "topped_up_balance");
                info.Available = !"false".Equals(HttpJson.Text(root, "is_available"),
                    StringComparison.OrdinalIgnoreCase);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool TryLimit(string body, out double limit)
        {
            limit = 0;
            try
            {
                limit = HttpJson.Number(HttpJson.Parse(body), "hard_limit_usd");
                return limit > 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static double Usage(string body)
        {
            try
            {
                return HttpJson.Number(HttpJson.Parse(body), "total_usage");
            }
            catch (Exception)
            {
                return 0;
            }
        }
    }
}
