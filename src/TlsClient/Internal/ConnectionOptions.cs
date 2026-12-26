namespace TlsClient.Internal
{
    /// <summary>连接层不可变参数：代理、超时与证书校验开关，隔离全局静态配置。</summary>
    internal sealed class ConnectionOptions
    {
        public ConnectionOptions(string proxy, int timeoutMilliseconds, bool validateServerCertificate)
        {
            Proxy = proxy;
            TimeoutMilliseconds = timeoutMilliseconds;
            ValidateServerCertificate = validateServerCertificate;
        }

        /// <summary>本次连接使用的代理地址；null 表示直连。</summary>
        public string Proxy { get; }

        /// <summary>TCP 连接与读写超时（毫秒）。</summary>
        public int TimeoutMilliseconds { get; }

        /// <summary>是否严格校验证书链与主机名。</summary>
        public bool ValidateServerCertificate { get; }
    }
}
