using System;
using System.Collections.Generic;
using System.Linq;

namespace TlsClient.Internal
{
    /// <summary>
    /// 浏览器配置定义：描述某一种浏览器的默认请求头、客户端提示头及请求头整理规则。
    /// </summary>
    internal sealed class BrowserProfileDefinition
    {
        private readonly bool _removeClientHintHeaders;
        private readonly KeyValuePair<string, string>[] _clientHints;

        /// <summary>对应的底层 TLS/HTTP2 配置枚举。</summary>
        public BrowserProfile Profile { get; }

        /// <summary>默认 User-Agent。</summary>
        public string DefaultUserAgent { get; }

        /// <summary>默认 Accept。</summary>
        public string DefaultAccept { get; }

        /// <summary>默认 Accept-Language。</summary>
        public string DefaultAcceptLanguage { get; }

        /// <summary>默认 Accept-Encoding。</summary>
        public string DefaultAcceptEncoding { get; }

        public BrowserProfileDefinition(
            BrowserProfile profile,
            string userAgent,
            string accept,
            string acceptLanguage,
            string acceptEncoding,
            bool removeClientHintHeaders,
            params KeyValuePair<string, string>[] clientHints)
        {
            Profile = profile;
            DefaultUserAgent = userAgent;
            DefaultAccept = accept;
            DefaultAcceptLanguage = acceptLanguage;
            DefaultAcceptEncoding = acceptEncoding;
            _removeClientHintHeaders = removeClientHintHeaders;
            _clientHints = clientHints ?? Array.Empty<KeyValuePair<string, string>>();
        }

        /// <summary>
        /// 按顺序整理请求头：按需移除 sec-ch-ua*、统一浏览器特征头、补充缺失的默认头与客户端提示头。
        /// </summary>
        public List<KeyValuePair<string, string>> BuildHeaders(IEnumerable<KeyValuePair<string, string>> headers)
        {
            var result = new List<KeyValuePair<string, string>>();
            if (headers != null)
            {
                foreach (var header in headers)
                    AddNormalizedHeader(result, header);
            }
            EnsureDefaultHeaders(result);
            EnsureClientHints(result);
            return result;
        }

        private void AddNormalizedHeader(List<KeyValuePair<string, string>> result, KeyValuePair<string, string> header)
        {
            string lowerKey = header.Key.ToLowerInvariant();
            if (_removeClientHintHeaders && lowerKey.StartsWith("sec-ch-ua"))
                return;
            result.Add(new KeyValuePair<string, string>(header.Key, NormalizeValue(lowerKey, header.Value)));
        }

        private void EnsureDefaultHeaders(List<KeyValuePair<string, string>> headers)
        {
            if (!headers.Any(h => string.Equals(h.Key, "user-agent", StringComparison.OrdinalIgnoreCase)))
                headers.Add(new KeyValuePair<string, string>("user-agent", DefaultUserAgent));
            if (!headers.Any(h => string.Equals(h.Key, "accept-encoding", StringComparison.OrdinalIgnoreCase)))
                headers.Add(new KeyValuePair<string, string>("accept-encoding", DefaultAcceptEncoding));
        }

        private void EnsureClientHints(List<KeyValuePair<string, string>> headers)
        {
            foreach (var hint in _clientHints)
            {
                if (!headers.Any(h => string.Equals(h.Key, hint.Key, StringComparison.OrdinalIgnoreCase)))
                    headers.Add(hint);
            }
        }

        private string NormalizeValue(string lowerKey, string originalValue)
        {
            switch (lowerKey)
            {
                case "user-agent":
                    return DefaultUserAgent;
                case "accept":
                    return IsHtmlAccept(originalValue) ? DefaultAccept : originalValue;
                case "accept-language":
                    return DefaultAcceptLanguage;
                case "accept-encoding":
                    return DefaultAcceptEncoding;
                default:
                    return originalValue;
            }
        }

        private static bool IsHtmlAccept(string value)
        {
            return string.IsNullOrWhiteSpace(value)
                || value.IndexOf("text/html", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
