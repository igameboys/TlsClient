using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace TlsClient.Internal
{
    /// <summary>
    /// 简单的 Cookie 容器：解析请求 Cookie 与响应 Set-Cookie，合并同名 Cookie 并输出请求头值。
    /// </summary>
    internal sealed class CookieJar
    {
        private readonly Dictionary<string, string> _cookies = new Dictionary<string, string>();

        public CookieJar(string cookieHeader)
        {
            AddFromCookieHeader(cookieHeader);
        }

        /// <summary>把请求头中的 Cookie 字符串（分号分隔）解析进容器。</summary>
        public void AddFromCookieHeader(string headerValue)
        {
            if (string.IsNullOrWhiteSpace(headerValue))
                return;
            foreach (string pair in headerValue.Split(';'))
            {
                int index = pair.IndexOf('=');
                if (index <= 0)
                    continue;
                string name = pair.Substring(0, index).Trim();
                string value = pair.Substring(index + 1).Trim();
                _cookies[name] = value;
            }
        }

        /// <summary>合并指定响应里的 Set-Cookie（多个 Set-Cookie 可能被逗号拼接）。</summary>
        public void MergeResponseCookies(HttpResponse response)
        {
            string setCookie;
            if (response?.Headers != null && response.Headers.TryGetValue("Set-Cookie", out setCookie))
                AddFromSetCookieHeader(setCookie);
        }

        /// <summary>解析 Set-Cookie 头，仅提取 name=value 并忽略 Path/Expires 等属性。</summary>
        private void AddFromSetCookieHeader(string headerValue)
        {
            if (string.IsNullOrWhiteSpace(headerValue))
                return;
            foreach (Match match in Regex.Matches(headerValue, @"(?:^|,\s*)([^=;,]+)=([^;,]*)"))
            {
                string name = match.Groups[1].Value.Trim();
                if (name.Length == 0)
                    continue;
                _cookies[name] = match.Groups[2].Value.Trim();
            }
        }

        /// <summary>把容器中的 Cookie 更新到请求头列表（保持 Cookie 原来的位置）。</summary>
        public void ApplyToHeaders(List<KeyValuePair<string, string>> headers)
        {
            string cookieValue = ToHeaderValue();
            int index = headers.FindIndex(h => string.Equals(h.Key, "cookie", StringComparison.OrdinalIgnoreCase));
            if (index >= 0)
                headers[index] = new KeyValuePair<string, string>(headers[index].Key, cookieValue);
            else
                headers.Add(new KeyValuePair<string, string>("cookie", cookieValue));
        }

        /// <summary>输出请求头使用的 "k1=v1; k2=v2" 形式 Cookie 字符串。</summary>
        public string ToHeaderValue()
        {
            return string.Join("; ", _cookies.Select(kv => kv.Key + "=" + kv.Value));
        }
    }
}
