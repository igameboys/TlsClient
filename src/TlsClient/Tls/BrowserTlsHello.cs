using BouncyCastleOrdered.Tls;
using BouncyCastleOrdered.Tls.Crypto;

namespace TlsClient.Tls
{
    /// <summary>
    /// 各浏览器 TLS ClientHello 的公共基类：保存目标主机名并统一使用不校验证书的认证回调。
    /// 子类只需关注协议版本、密码套件、key_share 组和扩展列表。
    /// </summary>
    internal abstract class BrowserTlsHello : DefaultTlsClient
    {
        /// <summary>目标主机名，用于构造 SNI(server_name) 扩展与证书主机名校验。</summary>
        protected readonly string Host;

        private readonly bool _validateCertificate;

        protected BrowserTlsHello(TlsCrypto crypto, string host, bool validateCertificate = false) : base(crypto)
        {
            Host = host;
            _validateCertificate = validateCertificate;
        }

        /// <summary>按配置返回严格校验或接受全部证书的认证回调。</summary>
        public override TlsAuthentication GetAuthentication()
        {
            return _validateCertificate
                ? (TlsAuthentication)new StrictCertificateAuthentication(Host)
                : new AcceptAllAuthentication();
        }
    }
}
