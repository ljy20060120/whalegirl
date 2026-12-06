using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace WhaleGirl
{
    internal sealed class ChatMessage
    {
        public string Role;
        public string Text;

        public ChatMessage(string role, string text)
        {
            Role = role;
            Text = text;
        }
    }

    internal sealed class ChatSettings
    {
        public string BaseUrl = string.Empty;
        public string ApiKey = string.Empty;
        public string Model = string.Empty;
        public string Origin = string.Empty;

        public string Endpoint
        {
            get
            {
                string baseUrl = (BaseUrl ?? string.Empty).TrimEnd('/');
                if (baseUrl.Length == 0)
                {
                    return string.Empty;
                }
                if (baseUrl.IndexOf("/chat/completions", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return baseUrl;
                }
                if (baseUrl.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
                {
                    return baseUrl + "/chat/completions";
                }
                return baseUrl + "/v1/chat/completions";
            }
        }

        public string Problem
        {
            get
            {
                if (BaseUrl.Length == 0)
                {
                    return "没有找到可用的接口地址。";
                }
                if (ApiKey.Length == 0)
                {
                    return "还没有填 chat_api_key（见 config.ini）。";
                }
                if (Model.Length == 0)
                {
                    return "没有找到可用的模型名。";
                }
                return string.Empty;
            }
        }

        public bool Ready
        {
            get { return Problem.Length == 0; }
        }
    }

    /// <summary>
    /// Talks to any OpenAI-compatible /chat/completions endpoint. By default it reuses the
    /// provider cc-switch currently has selected, so no separate key is needed; config.ini can
    /// override every field to point at OpenAI itself.
    /// </summary>
    internal static class ChatClient
    {
        private static readonly Regex KeyPattern =
            new Regex("\"(?:OPENAI_API_KEY|ANTHROPIC_AUTH_TOKEN|ANTHROPIC_API_KEY)\"\\s*:\\s*\\\\*\"([^\"\\\\]+)\\\\*\"",
                RegexOptions.Compiled);

        private static readonly Regex BaseUrlPattern =
            new Regex("base_url\\s*=\\s*\\\\*\"([^\"\\\\]+)\\\\*\"", RegexOptions.Compiled);

        private static readonly Regex ModelPattern =
            new Regex("model\\s*=\\s*\\\\*\"([^\"\\\\]+)\\\\*\"", RegexOptions.Compiled);

        public static ChatSettings Resolve(string dbPath, Func<string, string> config)
        {
            ChatSettings settings = new ChatSettings();

            string baseUrl = config("chat_base_url");
            string apiKey = config("chat_api_key");
            string model = config("chat_model");

            if (baseUrl.Length > 0 || apiKey.Length > 0)
            {
                settings.BaseUrl = baseUrl.Length > 0 ? baseUrl : "https://api.openai.com";
                settings.ApiKey = apiKey;
                settings.Model = model.Length > 0 ? model : "gpt-4o-mini";
                settings.Origin = "config.ini";
                return settings;
            }

            return ResolveProvider(dbPath, model);
        }

        /// <summary>
        /// Balance lookups deliberately ignore the chat_* overrides: pointing the chat at
        /// OpenAI must not stop the DeepSeek balance from being read.
        /// </summary>
        public static ChatSettings ResolveBalance(string dbPath, Func<string, string> config)
        {
            string baseUrl = config("balance_base_url");
            string apiKey = config("balance_api_key");
            if (baseUrl.Length > 0 || apiKey.Length > 0)
            {
                ChatSettings custom = new ChatSettings();
                custom.BaseUrl = baseUrl;
                custom.ApiKey = apiKey;
                custom.Model = "balance";
                custom.Origin = "config.ini";
                return custom;
            }

            // DeepSeek's balance has to stay readable even while another provider
            // is current, so look the DeepSeek row up by name.
            ChatSettings deepseek = ResolveProviderNamed(dbPath, "deepseek");
            if (deepseek.ApiKey.Length > 0)
            {
                return deepseek;
            }
            return ResolveProvider(dbPath, string.Empty);
        }

        /// <summary>
        /// Finds a provider row by name and, if its base_url points at the cc-switch
        /// loopback proxy, swaps in the vendor's real endpoint so the balance probe
        /// is not forwarded to whatever provider happens to be current.
        /// </summary>
        private static ChatSettings ResolveProviderNamed(string dbPath, string nameLike)
        {
            ChatSettings settings = new ChatSettings();
            try
            {
                using (Db db = Db.OpenReadOnly(dbPath))
                {
                    List<object[]> rows = db.Query(
                        "select name, settings_config from providers" +
                        " where lower(name) like '%" + nameLike.Replace("'", "''") + "%'" +
                        " order by is_current desc, (app_type = 'codex') desc limit 1");
                    if (rows.Count == 0)
                    {
                        return settings;
                    }

                    string raw = UsageSource.ToStringValue(rows[0][1]);
                    settings.Origin = "cc-switch · " + UsageSource.ToStringValue(rows[0][0]);

                    Match match = BaseUrlPattern.Match(raw);
                    if (match.Success)
                    {
                        settings.BaseUrl = match.Groups[1].Value;
                    }
                    match = KeyPattern.Match(raw);
                    if (match.Success)
                    {
                        settings.ApiKey = match.Groups[1].Value;
                    }

                    if (IsLoopback(settings.BaseUrl))
                    {
                        settings.BaseUrl = nameLike == "deepseek"
                            ? "https://api.deepseek.com"
                            : settings.BaseUrl;
                    }
                }
            }
            catch (Exception ex)
            {
                settings.Origin = "cc-switch 读取失败: " + ex.Message;
            }
            return settings;
        }

        private static bool IsLoopback(string url)
        {
            return url.Length > 0 &&
                   (url.IndexOf("127.0.0.1", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    url.IndexOf("localhost", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static ChatSettings ResolveProvider(string dbPath, string modelOverride)
        {
            ChatSettings settings = new ChatSettings();
            string model = modelOverride ?? string.Empty;

            // whatever cc-switch has selected right now
            try
            {
                using (Db db = Db.OpenReadOnly(dbPath))
                {
                    List<object[]> rows = db.Query(
                        "select name, settings_config from providers where is_current = 1" +
                        " order by (app_type = 'codex') desc limit 1");
                    if (rows.Count > 0)
                    {
                        string raw = UsageSource.ToStringValue(rows[0][1]);
                        settings.Origin = "cc-switch · " + UsageSource.ToStringValue(rows[0][0]);

                        Match match = BaseUrlPattern.Match(raw);
                        if (match.Success)
                        {
                            settings.BaseUrl = match.Groups[1].Value;
                        }
                        match = KeyPattern.Match(raw);
                        if (match.Success)
                        {
                            settings.ApiKey = match.Groups[1].Value;
                        }
                        match = ModelPattern.Match(raw);
                        settings.Model = model.Length > 0 ? model : (match.Success ? match.Groups[1].Value : string.Empty);
                    }
                }
            }
            catch (Exception ex)
            {
                settings.Origin = "cc-switch 读取失败: " + ex.Message;
            }

            return settings;
        }

        public static string Send(ChatSettings settings, List<ChatMessage> history, string systemPrompt,
            out string error)
        {
            error = null;
            if (!settings.Ready)
            {
                error = settings.Problem;
                return null;
            }

            List<object> messages = new List<object>();
            if (systemPrompt.Length > 0)
            {
                messages.Add(Envelope("system", systemPrompt));
            }
            foreach (ChatMessage message in history)
            {
                messages.Add(Envelope(message.Role, message.Text));
            }

            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["model"] = settings.Model;
            payload["messages"] = messages;
            payload["temperature"] = 0.7;
            payload["max_tokens"] = 800;
            payload["stream"] = false;

            System.Web.Script.Serialization.JavaScriptSerializer serializer =
                new System.Web.Script.Serialization.JavaScriptSerializer();
            serializer.MaxJsonLength = 8 * 1024 * 1024;

            string body = HttpJson.Post(settings.Endpoint, settings.ApiKey, serializer.Serialize(payload),
                out error);
            if (body == null)
            {
                return null;
            }

            try
            {
                Dictionary<string, object> root = HttpJson.Parse(body);
                object choices;
                if (root.TryGetValue("choices", out choices))
                {
                    object[] list = choices as object[];
                    if (list != null && list.Length > 0)
                    {
                        Dictionary<string, object> first = list[0] as Dictionary<string, object>;
                        if (first != null)
                        {
                            Dictionary<string, object> message = null;
                            object node;
                            if (first.TryGetValue("message", out node))
                            {
                                message = node as Dictionary<string, object>;
                            }
                            if (message != null)
                            {
                                string content = HttpJson.Text(message, "content");
                                if (content.Length == 0)
                                {
                                    // some reasoning models answer in a separate field
                                    content = HttpJson.Text(message, "reasoning_content");
                                }
                                if (content.Length > 0)
                                {
                                    return content;
                                }
                            }
                        }
                    }
                }
                error = HttpJson.ErrorMessage(body);
                if (error.Length == 0)
                {
                    error = "接口返回了无法解析的内容";
                }
                return null;
            }
            catch (Exception ex)
            {
                error = "解析返回失败: " + ex.Message;
                return null;
            }
        }

        private static Dictionary<string, object> Envelope(string role, string text)
        {
            Dictionary<string, object> item = new Dictionary<string, object>();
            item["role"] = role;
            item["content"] = text;
            return item;
        }
    }
}
