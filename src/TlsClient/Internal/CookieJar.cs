using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TlsClient.Internal
{
    /// <summary>
    /// 按 RFC 6265 管理 Cookie 作用域（Domain / Path / Secure / Max-Age / Expires）。
    /// 同名 Cookie 在不同域或路径下独立存储，发送请求时按目标 URI 筛选。
    /// </summary>
    internal sealed class CookieJar
    {
        private class CookieScope
        {
            public string Domain;
            public bool HostOnly;
            public string Path;
            public bool Secure;
        }

        private sealed class CookieEntry : CookieScope
        {
            public string Name;
            public string Value;
            public long Order;
        }

        private readonly List<CookieEntry> _cookies = new List<CookieEntry>();
        private long _nextOrder;

        /// <summary>用首跳请求 URI 与初始 Cookie 头构造容器；初始 Cookie 绑定该主机且路径为根。</summary>
        public CookieJar(Uri requestUri, string cookieHeader)
        {
            AddFromCookieHeader(cookieHeader, requestUri);
        }

        /// <summary>解析请求头中的 Cookie 字符串（分号分隔），绑定到当前请求主机。</summary>
        public void AddFromCookieHeader(string headerValue, Uri requestUri)
        {
            if (string.IsNullOrWhiteSpace(headerValue) || requestUri == null)
                return;
            foreach (string pair in headerValue.Split(';'))
                AddNameValuePair(pair, requestUri);
        }

        /// <summary>合并指定响应里的 Set-Cookie；优先使用逐条保留的原始列表。</summary>
        public void MergeResponseCookies(HttpResponse response, Uri responseUri)
        {
            if (response == null || responseUri == null)
                return;
            if (response.SetCookieHeaders != null && response.SetCookieHeaders.Count > 0)
            {
                foreach (string setCookie in response.SetCookieHeaders)
                    AddFromSetCookieHeader(setCookie, responseUri);
                return;
            }
            string raw;
            if (response.Headers != null && response.Headers.TryGetValue("Set-Cookie", out raw))
                AddFromSetCookieHeader(raw, responseUri);
        }

        /// <summary>清空容器内所有 Cookie。</summary>
        public void Clear()
        {
            _cookies.Clear();
        }

        /// <summary>按目标 URI 筛出可用 Cookie 并更新请求头；无可用 Cookie 时移除请求头。</summary>
        public void ApplyToHeaders(List<KeyValuePair<string, string>> headers, Uri requestUri)
        {
            string cookieValue = ToHeaderValue(requestUri);
            int index = headers.FindIndex(h => string.Equals(h.Key, "cookie", StringComparison.OrdinalIgnoreCase));
            if (cookieValue.Length == 0)
            {
                if (index >= 0)
                    headers.RemoveAt(index);
                return;
            }
            if (index >= 0)
                headers[index] = new KeyValuePair<string, string>(headers[index].Key, cookieValue);
            else
                headers.Add(new KeyValuePair<string, string>("cookie", cookieValue));
        }

        /// <summary>输出目标 URI 可携带的 "k1=v1; k2=v2" Cookie 字符串。</summary>
        public string ToHeaderValue(Uri requestUri)
        {
            if (requestUri == null)
                return "";
            var selected = new List<CookieEntry>();
            foreach (CookieEntry entry in _cookies)
            {
                if (Matches(entry, requestUri))
                    selected.Add(entry);
            }
            selected.Sort(CompareCookies);
            var builder = new StringBuilder();
            foreach (CookieEntry entry in selected)
            {
                if (builder.Length > 0)
                    builder.Append("; ");
                builder.Append(entry.Name).Append('=').Append(entry.Value);
            }
            return builder.ToString();
        }

        /// <summary>按 RFC 6265 §5.4 排序：路径更具体的优先，同长度按创建顺序。</summary>
        private static int CompareCookies(CookieEntry left, CookieEntry right)
        {
            int byPathLength = right.Path.Length.CompareTo(left.Path.Length);
            return byPathLength != 0 ? byPathLength : left.Order.CompareTo(right.Order);
        }

        /// <summary>解析单条 Set-Cookie：提取 name=value、作用域属性，并处理过期删除。</summary>
        private void AddFromSetCookieHeader(string headerValue, Uri responseUri)
        {
            if (string.IsNullOrWhiteSpace(headerValue))
                return;
            string[] parts = headerValue.Split(';');
            int index = parts[0].IndexOf('=');
            if (index <= 0)
                return;
            string name = parts[0].Substring(0, index).Trim();
            if (name.Length == 0)
                return;
            CookieScope scope = ParseAttributes(parts, responseUri);
            if (IsExpired(parts))
            {
                Remove(scope, name);
                return;
            }
            Upsert(new CookieEntry
            {
                Domain = scope.Domain,
                HostOnly = scope.HostOnly,
                Path = scope.Path,
                Secure = scope.Secure,
                Name = name,
                Value = parts[0].Substring(index + 1).Trim(),
                Order = _nextOrder++
            });
        }

        private void AddNameValuePair(string pair, Uri requestUri)
        {
            int index = pair.IndexOf('=');
            if (index <= 0)
                return;
            string name = pair.Substring(0, index).Trim();
            if (name.Length == 0)
                return;
            Upsert(new CookieEntry
            {
                Domain = AsciiHost(requestUri),
                HostOnly = true,
                Path = "/",
                Secure = false,
                Name = name,
                Value = pair.Substring(index + 1).Trim(),
                Order = _nextOrder++
            });
        }

        /// <summary>解析 Domain / Path / Secure 属性；非法 Domain 按 host-only 处理。</summary>
        private static CookieScope ParseAttributes(string[] parts, Uri responseUri)
        {
            var scope = new CookieScope
            {
                Domain = AsciiHost(responseUri),
                HostOnly = true,
                Path = DefaultPath(responseUri),
                Secure = false
            };
            for (int i = 1; i < parts.Length; i++)
            {
                string attribute = parts[i].Trim();
                if (attribute.StartsWith("Domain=", StringComparison.OrdinalIgnoreCase))
                    ApplyDomain(scope, attribute.Substring(7).Trim(), responseUri);
                else if (attribute.StartsWith("Path=", StringComparison.OrdinalIgnoreCase))
                    scope.Path = attribute.Substring(5).Trim();
                else if (attribute.Equals("Secure", StringComparison.OrdinalIgnoreCase))
                    scope.Secure = true;
            }
            return scope;
        }

        /// <summary>业务规则：Domain 只能是请求主机自身或其父域，且不得为裸 TLD，防止跨站设置 Cookie。</summary>
        private static void ApplyDomain(CookieScope scope, string attribute, Uri responseUri)
        {
            if (string.IsNullOrEmpty(attribute))
                return;
            string candidate = TlsHelloBuilder.ToAsciiHost(attribute.TrimStart('.')).ToLowerInvariant();
            string host = AsciiHost(responseUri);
            if (candidate.IndexOf('.') < 0)
                return;
            if (!host.Equals(candidate, StringComparison.Ordinal)
                && !host.EndsWith("." + candidate, StringComparison.Ordinal))
                return;
            scope.Domain = candidate;
            scope.HostOnly = false;
        }

        /// <summary>按 RFC 6265 §5.1.4 由请求路径推导默认 Cookie 路径。</summary>
        private static string DefaultPath(Uri uri)
        {
            string path = uri.AbsolutePath;
            int lastSlash = path.LastIndexOf('/');
            return lastSlash <= 0 ? "/" : path.Substring(0, lastSlash);
        }

        /// <summary>检查 Set-Cookie 属性是否表示已过期。</summary>
        private static bool IsExpired(string[] parts)
        {
            for (int i = 1; i < parts.Length; i++)
            {
                string attribute = parts[i].Trim();
                if (attribute.StartsWith("Max-Age=", StringComparison.OrdinalIgnoreCase))
                {
                    int maxAge;
                    if (int.TryParse(attribute.Substring(8).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out maxAge))
                        return maxAge <= 0;
                }
                else if (attribute.StartsWith("Expires=", StringComparison.OrdinalIgnoreCase))
                {
                    DateTime expires;
                    if (DateTime.TryParse(attribute.Substring(8).Trim(), CultureInfo.InvariantCulture,
                            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out expires))
                        return expires <= DateTime.UtcNow;
                }
            }
            return false;
        }

        /// <summary>判断 Cookie 的域、路径与 Secure 属性是否适用于目标请求。</summary>
        private static bool Matches(CookieEntry entry, Uri requestUri)
        {
            string host = AsciiHost(requestUri);
            if (entry.Secure && !string.Equals(requestUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
                return false;
            if (entry.HostOnly)
            {
                if (!host.Equals(entry.Domain, StringComparison.Ordinal))
                    return false;
            }
            else if (!host.Equals(entry.Domain, StringComparison.Ordinal)
                && !host.EndsWith("." + entry.Domain, StringComparison.Ordinal))
                return false;
            return MatchesPath(entry.Path, requestUri.AbsolutePath);
        }

        /// <summary>按 RFC 6265 §5.1.4 判断请求路径是否落在 Cookie 路径内（按目录边界匹配）。</summary>
        private static bool MatchesPath(string cookiePath, string requestPath)
        {
            if (string.IsNullOrEmpty(requestPath) || requestPath[0] != '/')
                requestPath = "/";
            if (!requestPath.StartsWith(cookiePath, StringComparison.Ordinal))
                return false;
            if (requestPath.Length == cookiePath.Length)
                return true;
            return cookiePath.Length == 0
                || cookiePath[cookiePath.Length - 1] == '/'
                || requestPath[cookiePath.Length] == '/';
        }

        private static string AsciiHost(Uri uri)
        {
            return TlsHelloBuilder.ToAsciiHost(uri.Host).ToLowerInvariant();
        }

        private int FindIndex(string domain, string path, string name, bool hostOnly)
        {
            for (int i = 0; i < _cookies.Count; i++)
            {
                CookieEntry entry = _cookies[i];
                if (entry.HostOnly == hostOnly
                    && entry.Name.Equals(name, StringComparison.Ordinal)
                    && entry.Domain.Equals(domain, StringComparison.Ordinal)
                    && entry.Path.Equals(path, StringComparison.Ordinal))
                    return i;
            }
            return -1;
        }

        private void Upsert(CookieEntry entry)
        {
            int index = FindIndex(entry.Domain, entry.Path, entry.Name, entry.HostOnly);
            if (index < 0)
            {
                _cookies.Add(entry);
                return;
            }
            entry.Order = _cookies[index].Order;
            _cookies[index] = entry;
        }

        private void Remove(CookieScope scope, string name)
        {
            int index = FindIndex(scope.Domain, scope.Path, name, scope.HostOnly);
            if (index >= 0)
                _cookies.RemoveAt(index);
        }
    }
}
