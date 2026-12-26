using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TlsClient.Internal
{
    /// <summary>
    /// 高层浏览器请求的公共执行器：负责重定向跟随、Cookie 合并以及同步/异步入口。
    /// 各浏览器客户端（<see cref="BrowserHttpClient"/> 的预设实例）只需传入对应的 <see cref="BrowserProfileDefinition"/> 与可选 <see cref="TlsClientOptions"/>。
    /// </summary>
    internal static class BrowserHttpExecutor
    {
        private const int MaxRedirects = 5;

        /// <summary>同步获取响应文本；网络或代理异常时返回空字符串。</summary>
        public static string GetContent(
            BrowserProfileDefinition profile,
            string url,
            IEnumerable<KeyValuePair<string, string>> headers = null,
            string proxy = null,
            TlsClientOptions options = null)
        {
            return GetContent(profile, url, headers, proxy, CancellationToken.None, options);
        }

        /// <summary>同步带代理获取响应文本，支持取消；网络或代理异常时返回空字符串。</summary>
        public static string GetContent(
            BrowserProfileDefinition profile,
            string url,
            IEnumerable<KeyValuePair<string, string>> headers,
            string proxy,
            CancellationToken cancellationToken,
            TlsClientOptions options = null)
        {
            HttpResponse response = GetResponse(profile, url, headers, proxy, cancellationToken, options);
            return response == null ? "" : response.Body;
        }

        /// <summary>异步获取响应文本；网络或代理异常时返回空字符串。</summary>
        public static Task<string> GetContentAsync(
            BrowserProfileDefinition profile,
            string url,
            IEnumerable<KeyValuePair<string, string>> headers = null,
            string proxy = null,
            TlsClientOptions options = null)
        {
            return Task.Run(() => GetContent(profile, url, headers, proxy, options));
        }

        /// <summary>异步带代理获取响应文本，支持取消。</summary>
        public static Task<string> GetContentAsync(
            BrowserProfileDefinition profile,
            string url,
            IEnumerable<KeyValuePair<string, string>> headers,
            string proxy,
            CancellationToken cancellationToken,
            TlsClientOptions options = null)
        {
            return Task.Run(() => GetContent(profile, url, headers, proxy, cancellationToken, options), cancellationToken);
        }

        /// <summary>
        /// 同步发送请求并返回完整响应；网络或代理异常时返回 null。
        /// 返回的 <see cref="HttpResponse.Cookie"/> 已包含传入 Cookie 与各次响应 Set-Cookie 的合并结果。
        /// </summary>
        public static HttpResponse GetResponse(
            BrowserProfileDefinition profile,
            string url,
            IEnumerable<KeyValuePair<string, string>> headers = null,
            string proxy = null,
            TlsClientOptions options = null)
        {
            return GetResponse(profile, url, headers, proxy, CancellationToken.None, options);
        }

        /// <summary>同步发送请求并返回完整响应，支持取消。</summary>
        public static HttpResponse GetResponse(
            BrowserProfileDefinition profile,
            string url,
            IEnumerable<KeyValuePair<string, string>> headers,
            string proxy,
            CancellationToken cancellationToken,
            TlsClientOptions options = null)
        {
            var requestHeaders = profile.BuildHeaders(headers);
            var cookieJar = new CookieJar(new Uri(url), FindHeaderValue(requestHeaders, "cookie"));
            ConnectionOptions connectionOptions = BuildConnectionOptions(proxy, options);
            HttpResponse response;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                response = SendFollowingRedirects(profile, url, requestHeaders, cookieJar, connectionOptions, options, cancellationToken);
            }
            catch (Exception ex) when (IsRequestFailure(ex))
            {
                if (cancellationToken.IsCancellationRequested)
                    throw new OperationCanceledException(cancellationToken);
                WriteLog(ex, null, options);
                return null;
            }
            return new HttpResponse(response.StatusCode, response.ReasonPhrase, response.Headers, response.Body,
                cookieJar.ToHeaderValue(new Uri(url)), response.SetCookieHeaders);
        }

        /// <summary>异步发送请求并返回完整响应；网络或代理异常时返回 null。</summary>
        public static Task<HttpResponse> GetResponseAsync(
            BrowserProfileDefinition profile,
            string url,
            IEnumerable<KeyValuePair<string, string>> headers = null,
            string proxy = null,
            TlsClientOptions options = null)
        {
            return Task.Run(() => GetResponse(profile, url, headers, proxy, options));
        }

        /// <summary>异步发送请求并返回完整响应，支持取消。</summary>
        public static Task<HttpResponse> GetResponseAsync(
            BrowserProfileDefinition profile,
            string url,
            IEnumerable<KeyValuePair<string, string>> headers,
            string proxy,
            CancellationToken cancellationToken,
            TlsClientOptions options = null)
        {
            return Task.Run(() => GetResponse(profile, url, headers, proxy, cancellationToken, options), cancellationToken);
        }

        /// <summary>构造连接参数：自定义实例完全隔离全局配置，预设实例继续读取全局静态设置。</summary>
        private static ConnectionOptions BuildConnectionOptions(string proxy, TlsClientOptions options)
        {
            return options == null
                ? new ConnectionOptions(proxy ?? TlsHttpClient.DefaultProxy,
                    TlsHttpClient.TimeoutMilliseconds, TlsHttpClient.ValidateServerCertificate)
                : options.ToConnectionOptions(proxy);
        }

        /// <summary>判定异常是否属于请求执行失败；参数、协议支持与取消类异常属于调用方错误，应直接抛出。</summary>
        private static bool IsRequestFailure(Exception ex)
        {
            return !(ex is ArgumentException)
                && !(ex is NotSupportedException)
                && !(ex is InvalidOperationException)
                && !(ex is OperationCanceledException);
        }

        /// <summary>统一输出日志：优先实例配置的回调，其次全局回调，最后输出到控制台。</summary>
        /// <param name="exception">原始异常；仅输出文本时为空。</param>
        /// <param name="message">非 2xx 文本消息；输出异常时为空。</param>
        /// <param name="options">客户端可选配置。</param>
        private static void WriteLog(Exception exception, string message, TlsClientOptions options)
        {
            Action<Exception> logger = options != null && options.ErrorLogger != null
                ? options.ErrorLogger
                : BrowserHttpClient.ErrorLogger;
            string text = message ?? exception.ToString();
            if (logger != null)
                logger(exception ?? new InvalidOperationException(text));
            else
                Console.WriteLine(text);
        }

        /// <summary>发送请求并手动跟随 3xx 重定向；所有跳转复用同一套连接参数。</summary>
        private static HttpResponse SendFollowingRedirects(
            BrowserProfileDefinition profile,
            string url,
            List<KeyValuePair<string, string>> requestHeaders,
            CookieJar cookieJar,
            ConnectionOptions connectionOptions,
            TlsClientOptions options,
            CancellationToken cancellationToken)
        {
            for (int redirectCount = 0; ; redirectCount++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                HttpResponse response = TlsHttpSender.Send(url, requestHeaders, connectionOptions, profile.Profile, cancellationToken);
                cookieJar.MergeResponseCookies(response, new Uri(url));

                string location;
                if (!TryGetRedirectLocation(response, redirectCount, out location))
                {
                    LogNonSuccess(response, url, options);
                    return response;
                }
                Uri nextUri;
                if (!Uri.TryCreate(new Uri(url), location, out nextUri) || nextUri.Scheme != Uri.UriSchemeHttps)
                    throw new NotSupportedException("重定向目标仅支持 https 地址: " + location);
                // AbsoluteUri 规范化为 punycode；CookieJar 按 Domain/Path/Secure 自动筛选，跨域不会携带原站点凭据
                url = nextUri.AbsoluteUri;
                cookieJar.ApplyToHeaders(requestHeaders, nextUri);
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

        private static void LogNonSuccess(HttpResponse response, string url, TlsClientOptions options)
        {
            if (response.IsSuccessStatusCode)
                return;
            WriteLog(null, $"HTTP {response.StatusCode} {response.ReasonPhrase}: {url}", options);
        }

        /// <summary>在请求头列表中查找指定名称的值（忽略大小写）。</summary>
        private static string FindHeaderValue(List<KeyValuePair<string, string>> headers, string name)
        {
            var header = headers.Find(h => string.Equals(h.Key, name, StringComparison.OrdinalIgnoreCase));
            return header.Key == null ? null : header.Value;
        }
    }
}
