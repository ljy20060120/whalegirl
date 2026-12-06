using System;
using System.Collections.Generic;
using System.Text;

namespace WhaleGirl
{
    /// <summary>
    /// Console probe for the two network features. Shows what was resolved and, when asked,
    /// performs one real request.
    ///   ChatProbe.exe &lt;db&gt; [--send] [--balance] [--url BASE] [--key KEY] [--model NAME] [--ask TEXT]
    /// </summary>
    internal static class ChatProbe
    {
        private static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;

            Dictionary<string, string> flags = new Dictionary<string, string>();
            string dbPath = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i].StartsWith("--"))
                {
                    string name = args[i].Substring(2);
                    string value = (i + 1 < args.Length && !args[i + 1].StartsWith("--"))
                        ? args[++i]
                        : "1";
                    flags[name] = value;
                }
                else if (dbPath == null)
                {
                    dbPath = args[i];
                }
            }
            if (string.IsNullOrEmpty(dbPath))
            {
                dbPath = UsageSource.DefaultDbPath();
            }

            Func<string, string> config = delegate(string key)
            {
                if (key == "chat_base_url") return flags.ContainsKey("url") ? flags["url"] : string.Empty;
                if (key == "chat_api_key") return flags.ContainsKey("key") ? flags["key"] : string.Empty;
                if (key == "chat_model") return flags.ContainsKey("model") ? flags["model"] : string.Empty;
                return string.Empty;
            };

            ChatSettings settings = ChatClient.Resolve(dbPath, config);
            Console.WriteLine("origin   : " + settings.Origin);
            Console.WriteLine("endpoint : " + settings.Endpoint);
            Console.WriteLine("model    : " + settings.Model);
            Console.WriteLine("api key  : " + Mask(settings.ApiKey));
            Console.WriteLine("ready    : " + settings.Ready + (settings.Ready ? "" : " -> " + settings.Problem));

            int status = 0;

            if (flags.ContainsKey("balance"))
            {
                BalanceInfo balance = BalanceClient.Fetch(settings.BaseUrl, settings.ApiKey);
                Console.WriteLine("balance  : ok=" + balance.Ok + " display=" + balance.Display +
                                  " available=" + balance.Available + " low=" + balance.Low);
                if (!balance.Ok)
                {
                    Console.WriteLine("           error=" + balance.Error);
                    status = 1;
                }
            }

            if (flags.ContainsKey("send"))
            {
                if (!settings.Ready)
                {
                    return 1;
                }

                string question = flags.ContainsKey("ask")
                    ? flags["ask"]
                    : "用一句话打个招呼，并说出我今天花了多少钱。";

                List<ChatMessage> history = new List<ChatMessage>();
                history.Add(new ChatMessage("user", question));

                UsageSnapshot snap = UsageSource.Load(dbPath);
                string system = "你是 DeepSeek 鲸鱼娘，说话简短。";
                if (snap.Ok)
                {
                    system += " 用户今日花费 " + (snap.TodayCost * 7.2).ToString("F2") + " 元人民币，" +
                              snap.TodayRequests + " 次请求。";
                }

                string error;
                string reply = ChatClient.Send(settings, history, system, out error);
                if (reply == null)
                {
                    Console.WriteLine("ERROR    : " + error);
                    return 1;
                }
                Console.WriteLine("reply    : " + reply);
            }
            return status;
        }

        private static string Mask(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return "<empty>";
            }
            return key.Length <= 10 ? key : key.Substring(0, 6) + "..." + key.Substring(key.Length - 4);
        }
    }
}
