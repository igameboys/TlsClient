using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TlsClient.Internal;

namespace TlsClient
{
    /// <summary>
    /// 基于不可变 <see cref="TlsClientOptions"/> 的底层 HTTPS 会话，配置独立于全局静态属性，可安全并发复用。
    /// 每次请求仍独立建连，不复用 TCP/TLS 连接。
    /// </summary>
    public sealed class TlsClientSession
    {
        private readonly TlsClientOptions _options;

        /// <summary>用指定配置创建会话；options 为 null 时使用默认配置。</summary>
        public TlsClientSession(TlsClientOptions options = null)
        {
            _options = options ?? TlsClientOptions.Default;
        }

        /// <summary>当前会话使用的不可变配置。</summary>
        public TlsClientOptions Options => _options;

        /// <summary>发送 GET 请求并返回完整响应（非 2xx 不抛异常）。</summary>
        /// <param name="url">请求地址，只支持 https://。</param>
        /// <param name="headers">请求头列表，按顺序输出。</param>
        /// <param name="proxy">可选代理地址，覆盖 <see cref="TlsClientOptions.Proxy"/>。</param>
        /// <param name="profile">TLS/HTTP 指纹配置。</param>
        /// <param name="cancellationToken">取消令牌。</param>
        public HttpResponse GetResponse(
            string url,
            IReadOnlyList<KeyValuePair<string, string>> headers = null,
            string proxy = null,
            BrowserProfile profile = BrowserProfile.Curl,
            CancellationToken cancellationToken = default)
        {
            return TlsHttpSender.Send(url, headers, _options.ToConnectionOptions(proxy), profile, cancellationToken);
        }

        /// <summary>异步发送 GET 请求并返回完整响应。</summary>
        public Task<HttpResponse> GetResponseAsync(
            string url,
            IReadOnlyList<KeyValuePair<string, string>> headers = null,
            string proxy = null,
            BrowserProfile profile = BrowserProfile.Curl,
            CancellationToken cancellationToken = default)
        {
            return Task.Run(() => GetResponse(url, headers, proxy, profile, cancellationToken), cancellationToken);
        }

        /// <summary>发送 GET 请求并返回响应文本；非 2xx 抛出 HttpRequestException。</summary>
        public string GetString(
            string url,
            IReadOnlyList<KeyValuePair<string, string>> headers = null,
            string proxy = null,
            BrowserProfile profile = BrowserProfile.Curl,
            CancellationToken cancellationToken = default)
        {
            return TlsHttpSender.GetString(url, headers, _options.ToConnectionOptions(proxy), profile, cancellationToken);
        }

        /// <summary>异步发送 GET 请求并返回响应文本；非 2xx 抛出 HttpRequestException。</summary>
        public Task<string> GetStringAsync(
            string url,
            IReadOnlyList<KeyValuePair<string, string>> headers = null,
            string proxy = null,
            BrowserProfile profile = BrowserProfile.Curl,
            CancellationToken cancellationToken = default)
        {
            return Task.Run(() => GetString(url, headers, proxy, profile, cancellationToken), cancellationToken);
        }
    }
}
