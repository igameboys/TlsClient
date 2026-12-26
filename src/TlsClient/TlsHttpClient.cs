using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TlsClient.Internal;

namespace TlsClient
{
    /// <summary>
    /// 底层静态 HTTPS GET 客户端门面（不依赖 curl.exe / native DLL / 代理程序）：
    /// 支持 Curl（TLS 1.2 + HTTP/1.1）与 Firefox / Chrome / Safari（TLS 1.3 + HTTP/2）指纹、代理与响应解压。
    /// 新代码推荐使用不可变配置构造 <see cref="TlsClientSession"/> 实例，避免全局静态状态。
    /// </summary>
    public static class TlsHttpClient
    {
        private static volatile string _defaultProxy;
        private static volatile int _timeoutMilliseconds = TlsClientOptions.DefaultTimeoutMilliseconds;
        private static volatile bool _validateServerCertificate;

        /// <summary>可选：默认代理地址；为 null 时直连。单次请求可用 proxy 参数覆盖。</summary>
        public static string DefaultProxy
        {
            get => _defaultProxy;
            set => _defaultProxy = value;
        }

        /// <summary>TCP 连接、读写超时时间（毫秒），默认 20000。</summary>
        public static int TimeoutMilliseconds
        {
            get => _timeoutMilliseconds;
            set => _timeoutMilliseconds = value;
        }

        /// <summary>
        /// 是否严格校验证书链与主机名，默认 false（沿用公开数据抓取场景的历史行为）。
        /// 敏感业务建议设为 true，或改用 <see cref="TlsClientOptions.WithCertificateValidation"/> 按实例开启。
        /// </summary>
        public static bool ValidateServerCertificate
        {
            get => _validateServerCertificate;
            set => _validateServerCertificate = value;
        }

        /// <summary>
        /// 发送 GET 请求并返回完整响应（非 2xx 不抛异常，由调用方判断）。
        /// </summary>
        /// <param name="url">请求地址，只支持 https://。</param>
        /// <param name="headers">请求头列表，按顺序输出。</param>
        /// <param name="proxy">可选代理地址，覆盖 <see cref="DefaultProxy"/>。</param>
        /// <param name="profile">浏览器配置，默认 Curl（TLS 1.2 + HTTP/1.1）。</param>
        public static HttpResponse GetResponse(
            string url,
            IReadOnlyList<KeyValuePair<string, string>> headers = null,
            string proxy = null,
            BrowserProfile profile = BrowserProfile.Curl)
        {
            return GetResponse(url, headers, proxy, profile, CancellationToken.None);
        }

        /// <summary>发送 GET 请求并返回完整响应，支持中断阻塞的握手与读写。</summary>
        public static HttpResponse GetResponse(
            string url,
            IReadOnlyList<KeyValuePair<string, string>> headers,
            string proxy,
            BrowserProfile profile,
            CancellationToken cancellationToken)
        {
            return TlsHttpSender.Send(url, headers, CreateOptions(proxy), profile, cancellationToken);
        }

        /// <summary>
        /// 异步发送 GET 请求并返回完整响应。
        /// 说明：BouncyCastle 的 TLS 握手与读写本身是同步阻塞的，这里通过线程池执行以避免阻塞调用线程。
        /// </summary>
        public static Task<HttpResponse> GetResponseAsync(
            string url,
            IReadOnlyList<KeyValuePair<string, string>> headers = null,
            string proxy = null,
            BrowserProfile profile = BrowserProfile.Curl)
        {
            return GetResponseAsync(url, headers, proxy, profile, CancellationToken.None);
        }

        /// <summary>异步发送 GET 请求并返回完整响应，支持取消。</summary>
        public static Task<HttpResponse> GetResponseAsync(
            string url,
            IReadOnlyList<KeyValuePair<string, string>> headers,
            string proxy,
            BrowserProfile profile,
            CancellationToken cancellationToken)
        {
            return Task.Run(() => GetResponse(url, headers, proxy, profile, cancellationToken), cancellationToken);
        }

        /// <summary>异步发送 GET 请求并返回响应文本；非 2xx 抛出 HttpRequestException。</summary>
        public static Task<string> GetStringAsync(
            string url,
            IReadOnlyList<KeyValuePair<string, string>> headers = null,
            string proxy = null,
            BrowserProfile profile = BrowserProfile.Curl)
        {
            return GetStringAsync(url, headers, proxy, profile, CancellationToken.None);
        }

        /// <summary>异步发送 GET 请求并返回响应文本，支持取消；非 2xx 抛出 HttpRequestException。</summary>
        public static Task<string> GetStringAsync(
            string url,
            IReadOnlyList<KeyValuePair<string, string>> headers,
            string proxy,
            BrowserProfile profile,
            CancellationToken cancellationToken)
        {
            return Task.Run(() => GetString(url, headers, proxy, profile, cancellationToken), cancellationToken);
        }

        /// <summary>发送 GET 请求并返回响应文本；非 2xx 抛出 HttpRequestException。</summary>
        public static string GetString(
            string url,
            IReadOnlyList<KeyValuePair<string, string>> headers = null,
            string proxy = null,
            BrowserProfile profile = BrowserProfile.Curl)
        {
            return GetString(url, headers, proxy, profile, CancellationToken.None);
        }

        /// <summary>发送 GET 请求并返回响应文本，支持取消；非 2xx 抛出 HttpRequestException。</summary>
        public static string GetString(
            string url,
            IReadOnlyList<KeyValuePair<string, string>> headers,
            string proxy,
            BrowserProfile profile,
            CancellationToken cancellationToken)
        {
            return TlsHttpSender.GetString(url, headers, CreateOptions(proxy), profile, cancellationToken);
        }

        /// <summary>用全局静态配置的当前快照构造连接参数。</summary>
        private static ConnectionOptions CreateOptions(string proxy)
        {
            return new ConnectionOptions(proxy ?? DefaultProxy, TimeoutMilliseconds, ValidateServerCertificate);
        }
    }
}
