using System;
using TlsClient.Internal;

namespace TlsClient
{
    /// <summary>
    /// 不可变的客户端配置：代理、超时、服务端证书校验与错误日志回调。
    /// 推荐通过 <see cref="TlsClientSession"/> 或 <see cref="BrowserHttpClient.Create"/> 按实例传入，避免共享全局可变状态。
    /// </summary>
    public sealed class TlsClientOptions
    {
        /// <summary>默认 TCP 连接与读写超时（毫秒）。</summary>
        public const int DefaultTimeoutMilliseconds = 20000;

        /// <summary>默认配置：直连、20 秒超时、不校验证书、输出到控制台。</summary>
        public static TlsClientOptions Default { get; } = new TlsClientOptions();

        /// <summary>构造一份不可变配置。</summary>
        /// <param name="proxy">默认代理地址；null 表示直连，单次请求可覆盖。</param>
        /// <param name="timeoutMilliseconds">TCP 连接与读写超时（毫秒），0 表示不设超时。</param>
        /// <param name="validateServerCertificate">是否严格校验证书链与主机名；默认 false 保持历史兼容。</param>
        /// <param name="errorLogger">高层客户端的错误与非 2xx 日志回调；null 表示输出到控制台。</param>
        public TlsClientOptions(
            string proxy = null,
            int timeoutMilliseconds = DefaultTimeoutMilliseconds,
            bool validateServerCertificate = false,
            Action<Exception> errorLogger = null)
        {
            if (timeoutMilliseconds < 0)
                throw new ArgumentOutOfRangeException(nameof(timeoutMilliseconds), "超时时间不能为负数");
            Proxy = string.IsNullOrWhiteSpace(proxy) ? null : proxy.Trim();
            TimeoutMilliseconds = timeoutMilliseconds;
            ValidateServerCertificate = validateServerCertificate;
            ErrorLogger = errorLogger;
        }

        /// <summary>默认代理地址，为 null 时直连。</summary>
        public string Proxy { get; }

        /// <summary>TCP 连接与读写超时（毫秒）。</summary>
        public int TimeoutMilliseconds { get; }

        /// <summary>是否启用严格服务端证书校验。</summary>
        public bool ValidateServerCertificate { get; }

        /// <summary>高层客户端错误日志回调，为 null 时输出到控制台。</summary>
        public Action<Exception> ErrorLogger { get; }

        /// <summary>返回替换默认代理后的新配置。</summary>
        public TlsClientOptions WithProxy(string proxy)
        {
            return new TlsClientOptions(proxy, TimeoutMilliseconds, ValidateServerCertificate, ErrorLogger);
        }

        /// <summary>返回替换超时时间后的新配置。</summary>
        public TlsClientOptions WithTimeout(int timeoutMilliseconds)
        {
            return new TlsClientOptions(Proxy, timeoutMilliseconds, ValidateServerCertificate, ErrorLogger);
        }

        /// <summary>返回替换证书校验开关后的新配置。</summary>
        public TlsClientOptions WithCertificateValidation(bool validateServerCertificate)
        {
            return new TlsClientOptions(Proxy, TimeoutMilliseconds, validateServerCertificate, ErrorLogger);
        }

        /// <summary>返回替换错误日志回调后的新配置。</summary>
        public TlsClientOptions WithErrorLogger(Action<Exception> errorLogger)
        {
            return new TlsClientOptions(Proxy, TimeoutMilliseconds, ValidateServerCertificate, errorLogger);
        }

        /// <summary>转换为内部连接配置；单次请求的 proxy 参数优先于实例默认代理。</summary>
        internal ConnectionOptions ToConnectionOptions(string proxyOverride = null)
        {
            string effectiveProxy = string.IsNullOrWhiteSpace(proxyOverride) ? Proxy : proxyOverride.Trim();
            return new ConnectionOptions(effectiveProxy, TimeoutMilliseconds, ValidateServerCertificate);
        }
    }
}
