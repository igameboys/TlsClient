using System;
using System.Collections.Generic;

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
            EnsureDefaultHeadersAndClientHints(result);
            return result;
        }

        /// <summary>规范化单个请求头并按名称去重，避免重复头破坏 HTTP/2 指纹校验。</summary>
        private void AddNormalizedHeader(List<KeyValuePair<string, string>> result, KeyValuePair<string, string> header)
        {
            string lowerKey = header.Key.ToLowerInvariant();
            if (_removeClientHintHeaders && lowerKey.StartsWith("sec-ch-ua", StringComparison.Ordinal))
                return;
            string value = NormalizeValue(lowerKey, header.Value);
            int existing = result.FindIndex(h => string.Equals(h.Key, lowerKey, StringComparison.OrdinalIgnoreCase));
            if (existing < 0)
            {
                result.Add(new KeyValuePair<string, string>(header.Key, value));
                return;
            }
            // 业务规则：Cookie 用 "; " 合并以保留全部键值对；其他同名头以最后一次为准
            result[existing] = new KeyValuePair<string, string>(
                result[existing].Key,
                lowerKey == "cookie" ? JoinCookie(result[existing].Value, value) : value);
        }

        private static string JoinCookie(string oldValue, string value)
        {
            if (string.IsNullOrEmpty(oldValue))
                return value ?? "";
            if (string.IsNullOrEmpty(value))
                return oldValue;
            return oldValue + "; " + value;
        }

        private void EnsureDefaultHeadersAndClientHints(List<KeyValuePair<string, string>> headers)
        {
            bool hasUserAgent = false;
            bool hasAcceptLanguage = false;
            bool hasAcceptEncoding = false;
            bool[] hintPresent = _clientHints.Length > 0 ? new bool[_clientHints.Length] : null;
            for (int i = 0; i < headers.Count; i++)
            {
                string key = headers[i].Key;
                if (string.Equals(key, "user-agent", StringComparison.OrdinalIgnoreCase))
                    hasUserAgent = true;
                else if (string.Equals(key, "accept-language", StringComparison.OrdinalIgnoreCase))
                    hasAcceptLanguage = true;
                else if (string.Equals(key, "accept-encoding", StringComparison.OrdinalIgnoreCase))
                    hasAcceptEncoding = true;
                MarkClientHints(hintPresent, key);
            }
            if (!hasUserAgent)
                headers.Add(new KeyValuePair<string, string>("user-agent", DefaultUserAgent));
            if (!hasAcceptLanguage)
                headers.Add(new KeyValuePair<string, string>("accept-language", DefaultAcceptLanguage));
            if (!hasAcceptEncoding)
                headers.Add(new KeyValuePair<string, string>("accept-encoding", DefaultAcceptEncoding));
            AppendMissingClientHints(headers, hintPresent);
        }

        /// <summary>标记调用方已显式提供的客户端提示头，避免重复补充。</summary>
        private void MarkClientHints(bool[] hintPresent, string key)
        {
            if (hintPresent == null)
                return;
            for (int h = 0; h < _clientHints.Length; h++)
            {
                if (!hintPresent[h] && string.Equals(key, _clientHints[h].Key, StringComparison.OrdinalIgnoreCase))
                    hintPresent[h] = true;
            }
        }

        /// <summary>补充缺失的浏览器客户端提示头。</summary>
        private void AppendMissingClientHints(List<KeyValuePair<string, string>> headers, bool[] hintPresent)
        {
            if (hintPresent == null)
                return;
            for (int h = 0; h < _clientHints.Length; h++)
            {
                if (!hintPresent[h])
                    headers.Add(_clientHints[h]);
            }
        }

        private string NormalizeValue(string lowerKey, string originalValue)
        {
            switch (lowerKey)
            {
                // 业务规则：允许调用方显式指定 User-Agent 以适配目标站版本校验；留空时仍使用当前浏览器默认值
                case "user-agent":
                    return string.IsNullOrWhiteSpace(originalValue) ? DefaultUserAgent : originalValue;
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
