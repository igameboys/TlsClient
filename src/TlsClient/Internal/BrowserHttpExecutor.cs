using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace TlsClient.Internal
{
    /// <summary>
    /// 高层浏览器请求的公共执行器：负责重定向跟随、Cookie 合并以及同步/异步入口。
    /// 各浏览器客户端（<see cref="BrowserHttpClient"/> 的预设实例）只需传入对应的 <see cref="BrowserProfileDefinition"/>。
    /// </summary>
    internal static class BrowserHttpExecutor
    {
        private const int MaxRedirects = 5;

        /// <summary>同步获取响应文本；网络或代理异常时返回空字符串。</summary>
        public static string GetContent(
            BrowserProfileDefinition profile,
            string url,
            IEnumerable<KeyValuePair<string, string>> headers = null)
        {
            return GetContent(profile, url, headers, null);
        }

        /// <summary>同步带代理获取响应文本；网络或代理异常时返回空字符串。</summary>
        public static string GetContent(
            BrowserProfileDefinition profile,
            string url,
            IEnumerable<KeyValuePair<string, string>> headers,
            string proxy)
        {
            HttpResponse response = GetResponse(profile, url, headers, proxy);
            return response == null ? "" : response.Body;
        }

        /// <summary>异步获取响应文本；网络或代理异常时返回空字符串。</summary>
        public static Task<string> GetContentAsync(
            BrowserProfileDefinition profile,
            string url,
            IEnumerable<KeyValuePair<string, string>> headers = null)
        {
            return Task.Run(() => GetContent(profile, url, headers));
        }

        /// <summary>异步带代理获取响应文本；网络或代理异常时返回空字符串。</summary>
        public static Task<string> GetContentAsync(
            BrowserProfileDefinition profile,
            string url,
            IEnumerable<KeyValuePair<string, string>> headers,
            string proxy)
        {
            return Task.Run(() => GetContent(profile, url, headers, proxy));
        }

        /// <summary>
        /// 同步发送请求并返回完整响应；网络或代理异常时返回 null。
        /// 返回的 <see cref="HttpResponse.Cookie"/> 已包含传入 Cookie 与各次响应 Set-Cookie 的合并结果。
        /// </summary>
        public static HttpResponse GetResponse(
            BrowserProfileDefinition profile,
            string url,
            IEnumerable<KeyValuePair<string, string>> headers = null,
            string proxy = null)
        {
            var requestHeaders = profile.BuildHeaders(headers);
            var cookieJar = new CookieJar(FindHeaderValue(requestHeaders, "cookie"));
            HttpResponse response;
            try
            {
                response = SendFollowingRedirects(profile, url, requestHeaders, cookieJar, proxy);
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
                return null;
            }
            return new HttpResponse(response.StatusCode, response.ReasonPhrase, response.Headers, response.Body, cookieJar.ToHeaderValue());
        }

        /// <summary>异步发送请求并返回完整响应；网络或代理异常时返回 null。</summary>
        public static Task<HttpResponse> GetResponseAsync(
            BrowserProfileDefinition profile,
            string url,
            IEnumerable<KeyValuePair<string, string>> headers = null,
            string proxy = null)
        {
            return Task.Run(() => GetResponse(profile, url, headers, proxy));
        }

        /// <summary>发送请求并手动跟随 3xx 重定向；所有跳转复用同一个代理地址。</summary>
        private static HttpResponse SendFollowingRedirects(
            BrowserProfileDefinition profile,
            string url,
            List<KeyValuePair<string, string>> requestHeaders,
            CookieJar cookieJar,
            string proxy)
        {
            for (int redirectCount = 0; ; redirectCount++)
            {
                HttpResponse response = TlsHttpClient.GetResponse(url, requestHeaders, proxy, profile.Profile);
                cookieJar.MergeResponseCookies(response);

                string location;
                if (!TryGetRedirectLocation(response, redirectCount, out location))
                {
                    LogNonSuccess(response, url);
                    return response;
                }
                url = new Uri(new Uri(url), location).ToString();
                cookieJar.ApplyToHeaders(requestHeaders);
            }
        }

        private static bool TryGetRedirectLocation(HttpResponse response, int redirectCount, out string location)
        {
            location = null;
            return redirectCount < MaxRedirects
                && IsRedirect(response.StatusCode)
                && response.Headers.TryGetValue("Location", out location)
                && !string.IsNullOrWhiteSpace(location);
        }

        private static bool IsRedirect(int statusCode)
        {
            return statusCode == 301 || statusCode == 302 || statusCode == 303 || statusCode == 307 || statusCode == 308;
        }

        private static void LogNonSuccess(HttpResponse response, string url)
        {
            if (!response.IsSuccessStatusCode)
                Console.WriteLine($"HTTP {response.StatusCode} {response.ReasonPhrase}: {url}");
        }

        private static string FindHeaderValue(List<KeyValuePair<string, string>> headers, string name)
        {
            var header = headers.Find(h => string.Equals(h.Key, name, StringComparison.OrdinalIgnoreCase));
            return header.Key == null ? null : header.Value;
        }
    }
}
