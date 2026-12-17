using Org.BouncyCastle.Tls;
using Org.BouncyCastle.Tls.Crypto;

namespace TlsClient.Tls
{
    /// <summary>
    /// 各浏览器 TLS ClientHello 的公共基类：保存目标主机名并统一使用不校验证书的认证回调。
    /// 子类只需关注协议版本、密码套件、key_share 组和扩展列表。
    /// </summary>
    internal abstract class BrowserTlsHello : DefaultTlsClient
    {
        /// <summary>目标主机名，用于构造 SNI(server_name) 扩展。</summary>
        protected readonly string Host;

        protected BrowserTlsHello(TlsCrypto crypto, string host) : base(crypto)
        {
            Host = host;
        }

        /// <summary>统一返回不做服务端证书校验的认证回调。</summary>
        public override TlsAuthentication GetAuthentication()
        {
            return new AcceptAllAuthentication();
        }
    }
}
