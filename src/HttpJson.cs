using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

namespace WhaleGirl
{
    /// <summary>Small JSON-over-HTTP helper shared by the chat and balance clients.</summary>
    internal static class HttpJson
    {
        static HttpJson()
        {
            // .NET Framework still negotiates down to TLS 1.0 on some machines; every
            // endpoint this app talks to needs at least TLS 1.2.
            ServicePointManager.SecurityProtocol =
                SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
            ServicePointManager.Expect100Continue = false;
            ServicePointManager.DefaultConnectionLimit = 8;
        }

        public static string Get(string url, string bearer, out string error)
        {
            return Execute(url, bearer, null, out error);
        }

        public static string Post(string url, string bearer, string json, out string error)
        {
            return Execute(url, bearer, json, out error);
        }

        public static Dictionary<string, object> Parse(string json)
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = 8 * 1024 * 1024;
            return (Dictionary<string, object>)serializer.DeserializeObject(json);
        }

        public static string Text(Dictionary<string, object> map, string key)
        {
            object value;
            if (map != null && map.TryGetValue(key, out value) && value != null)
            {
                return value.ToString();
            }
            return string.Empty;
        }

        public static double Number(Dictionary<string, object> map, string key)
        {
            double parsed;
            return double.TryParse(Text(map, key), System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out parsed) ? parsed : 0.0;
        }

        /// <summary>Pulls a human readable message out of an error body.</summary>
        public static string ErrorMessage(string body)
        {
            if (string.IsNullOrEmpty(body))
            {
                return string.Empty;
            }
            try
            {
                Dictionary<string, object> root = Parse(body);
                object node;
                if (root.TryGetValue("error", out node) && node != null)
                {
                    Dictionary<string, object> map = node as Dictionary<string, object>;
                    if (map != null)
                    {
                        string message = Text(map, "message");
                        if (message.Length > 0)
                        {
                            return message;
                        }
                    }
                    return node.ToString();
                }
                if (root.TryGetValue("message", out node) && node != null)
                {
                    return node.ToString();
                }
            }
            catch (Exception)
            {
                // not JSON; fall through to the raw body
            }
            return body.Length > 300 ? body.Substring(0, 300) : body;
        }

        private static string Execute(string url, string bearer, string json, out string error)
        {
            error = null;
            try
            {
                HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
                request.Method = json == null ? "GET" : "POST";
                request.Accept = "application/json";
                request.UserAgent = "DeepSeekWhaleGirlPet/1.0";
                request.Timeout = 90000;
                request.ReadWriteTimeout = 90000;
                if (bearer.Length > 0)
                {
                    request.Headers["Authorization"] = "Bearer " + bearer;
                }

                if (json != null)
                {
                    byte[] body = Encoding.UTF8.GetBytes(json);
                    request.ContentType = "application/json";
                    request.ContentLength = body.Length;
                    using (Stream stream = request.GetRequestStream())
                    {
                        stream.Write(body, 0, body.Length);
                    }
                }

                using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                using (StreamReader reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                {
                    return reader.ReadToEnd();
                }
            }
            catch (WebException ex)
            {
                error = Describe(ex);
                return null;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return null;
            }
        }

        private static string Describe(WebException ex)
        {
            HttpWebResponse response = ex.Response as HttpWebResponse;
            if (response == null)
            {
                return ex.Message;
            }

            string detail = string.Empty;
            try
            {
                using (StreamReader reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                {
                    detail = ErrorMessage(reader.ReadToEnd());
                }
            }
            catch (Exception)
            {
                // the body may be empty; the status code still tells us something
            }

            string status = ((int)response.StatusCode).ToString() + " " + response.StatusDescription;
            return detail.Length > 0 ? status + " · " + detail : status;
        }
    }
}
