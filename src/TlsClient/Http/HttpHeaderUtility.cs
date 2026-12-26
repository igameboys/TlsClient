using System;
using System.Collections.Generic;

namespace TlsClient.Http
{
    /// <summary>
    /// HTTP 响应头合并工具：HTTP/1.1 与 HTTP/2 共用。
    /// 同名响应头用 ", " 拼接；Set-Cookie 按 RFC 7230 单独逐条保留，不做逗号拼接。
    /// </summary>
    internal static class HttpHeaderUtility
    {
        /// <summary>是否为 Set-Cookie 头。</summary>
        public static bool IsSetCookie(string name)
        {
            return string.Equals(name, "Set-Cookie", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>向头字典追加或合并一个响应头；Set-Cookie 仅保留首条供 TryGetHeader 使用。</summary>
        public static void Append(Dictionary<string, string> headers, string name, string value)
        {
            Append(headers, null, name, value);
        }

        /// <summary>向头字典追加或合并一个响应头，并把每条 Set-Cookie 单独收集到 setCookieHeaders。</summary>
        public static void Append(Dictionary<string, string> headers, List<string> setCookieHeaders, string name, string value)
        {
            if (IsSetCookie(name))
            {
                if (setCookieHeaders != null)
                    setCookieHeaders.Add(value);
                if (!headers.ContainsKey(name))
                    headers[name] = value;
                return;
            }

            string oldValue;
            headers[name] = headers.TryGetValue(name, out oldValue)
                ? oldValue + ", " + value
                : value;
        }
    }
}
