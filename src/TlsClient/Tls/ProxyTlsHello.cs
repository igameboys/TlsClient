using BouncyCastleOrdered.Tls;
using BouncyCastleOrdered.Tls.Crypto;
using System;
using System.Collections.Generic;
using TlsClient.Internal;

namespace TlsClient.Tls
{
    /// <summary>
    /// 连接 HTTPS 代理时使用的通用 TLS 1.2 客户端：只携带 SNI 与通用扩展，不复用目标站点的浏览器指纹。
    /// 业务规则：代理 TLS 栈通常不支持浏览器专属扩展（如 ALPS / compress_certificate），需与目标握手解耦。
    /// </summary>
    internal sealed class ProxyTlsHello : DefaultTlsClient
    {
        private static readonly ProtocolVersion[] Versions = { ProtocolVersion.TLSv12 };
        private static readonly byte[] ExtRenegotiationInfo = { 0x00 };

        private readonly string _host;
        private readonly bool _validateCertificate;

        public ProxyTlsHello(TlsCrypto crypto, string host, bool validateCertificate) : base(crypto)
        {
            _host = host;
            _validateCertificate = validateCertificate;
        }

        /// <summary>仅协商 TLS 1.2，使用 BouncyCastle 默认密码套件。</summary>
        public override ProtocolVersion[] GetProtocolVersions()
        {
            return (ProtocolVersion[])Versions.Clone();
        }

        /// <summary>仅发送 server_name、extended_master_secret 与 renegotiation_info 三个通用扩展。</summary>
        public override IDictionary<int, byte[]> GetClientExtensions()
        {
            return new Dictionary<int, byte[]>
            {
                { 0, TlsHelloBuilder.BuildServerNameExtension(_host) },
                { 23, Array.Empty<byte>() },
                { 65281, ExtRenegotiationInfo }
            };
        }

        /// <summary>按配置返回代理证书校验策略。</summary>
        public override TlsAuthentication GetAuthentication()
        {
            return _validateCertificate
                ? (TlsAuthentication)new StrictCertificateAuthentication(_host)
                : new AcceptAllAuthentication();
        }
    }
}
