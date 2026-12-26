using BouncyCastleOrdered.Tls;
using BouncyCastleOrdered.Tls.Crypto;
using System;
using System.Collections.Generic;
using TlsClient.Internal;

namespace TlsClient.Tls
{
    /// <summary>
    /// Chrome 120 的 TLS 1.3 ClientHello 指纹（JA3: 771,4865-4866-4867-49195-49199-49196-49200-52393-52392-49171-49172-156-157-47-53,0-23-65281-10-11-35-16-5-13-18-51-45-43-27-21,29-23-24,0）。
    /// 业务规则：不发送 ALPS 扩展 17513（application_settings），因带该扩展的 Chrome 120 指纹会触发 Cloudflare Managed Challenge（403 + cf-mitigated: challenge）；移除后 TLS + HTTP/2 指纹可稳定通过。
    /// 扩展顺序与 Chrome 一致，ALPN 为 h2, http/1.1，配合 HTTP/2 使用。
    /// </summary>
    internal sealed class ChromeTlsHello : BrowserTlsHello
    {
        private static readonly ProtocolVersion[] Versions = { ProtocolVersion.TLSv13, ProtocolVersion.TLSv12 };
        private static readonly int[] CipherSuites =
        {
            0x1301, 0x1302, 0x1303,
            0xC02B, 0xC02F, 0xC02C, 0xC030, 0xCCA9, 0xCCA8,
            0xC013, 0xC014, 0x009C, 0x009D, 0x002F, 0x0035
        };
        private static readonly IList<int> KeyShareGroups = Array.AsReadOnly(new[] { NamedGroup.x25519 });

        private static readonly byte[] ExtSupportedGroups = TlsHelloBuilder.ParseHex("0006001d00170018");
        private static readonly byte[] ExtEcPointFormats = TlsHelloBuilder.ParseHex("0100");
        private static readonly byte[] ExtAlpn = TlsHelloBuilder.ParseHex("000c02683208687474702f312e31");
        private static readonly byte[] ExtStatusRequest = TlsHelloBuilder.ParseHex("0100000000");
        private static readonly byte[] ExtSignatureAlgorithms = TlsHelloBuilder.ParseHex("001004030804040105030805050108060601");
        private static readonly byte[] ExtPskKeyExchangeModes = TlsHelloBuilder.ParseHex("0101");
        private static readonly byte[] ExtCompressCertificate = TlsHelloBuilder.ParseHex("020001");
        private static readonly byte[] ExtRenegotiationInfo = { 0x00 };

        /// <summary>构造 Chrome 指纹客户端；validateCertificate 为 true 时启用严格证书校验。</summary>
        public ChromeTlsHello(TlsCrypto crypto, string host, bool validateCertificate = false)
            : base(crypto, host, validateCertificate)
        {
        }

        /// <summary>精确控制 Chrome 120 的 ClientHello 扩展顺序，与 JA3 注释中的顺序一致。</summary>
        public override int[] ClientHelloExtensionOrder => new[]
        {
            0, 23, 65281, 10, 11, 35, 16, 5, 13, 18, 51, 45, 43, 27, 21
        };

        /// <summary>支持 TLS 1.3 与 TLS 1.2。</summary>
        public override ProtocolVersion[] GetProtocolVersions()
        {
            return (ProtocolVersion[])Versions.Clone();
        }

        /// <summary>Chrome JA3 中的 15 个密码套件，顺序固定。</summary>
        public override int[] GetCipherSuites()
        {
            return (int[])CipherSuites.Clone();
        }

        /// <summary>Chrome 首轮 key_share 只携带 x25519。</summary>
        public override IList<int> GetEarlyKeyShareGroups()
        {
            return KeyShareGroups;
        }

        /// <summary>
        /// Chrome 风格的扩展字典，键的插入顺序即 ClientHello 扩展顺序。
        /// key_share(51) 与 supported_versions(43) 使用空占位，由 BouncyCastle 原地覆盖。
        /// </summary>
        public override IDictionary<int, byte[]> GetClientExtensions()
        {
            return new Dictionary<int, byte[]>
            {
                { 0, TlsHelloBuilder.BuildServerNameExtension(Host) },                 // server_name
                { 23, Array.Empty<byte>() },                                            // extended_master_secret
                { 65281, ExtRenegotiationInfo },                                        // renegotiation_info
                { 10, ExtSupportedGroups },                                             // supported_groups
                { 11, ExtEcPointFormats },                                              // ec_point_formats: uncompressed
                { 35, Array.Empty<byte>() },                                            // session_ticket
                { 16, ExtAlpn },                                                        // ALPN: h2, http/1.1
                { 5, ExtStatusRequest },                                                // status_request: ocsp
                { 13, ExtSignatureAlgorithms },                                         // signature_algorithms
                { 18, Array.Empty<byte>() },                                            // signed_certificate_timestamp
                { 51, Array.Empty<byte>() },                                            // key_share（占位）
                { 45, ExtPskKeyExchangeModes },                                         // psk_key_exchange_modes: psk_dhe_ke
                { 43, Array.Empty<byte>() },                                            // supported_versions（占位）
                { 27, ExtCompressCertificate },                                         // compress_certificate: zlib
                // 不发送 ALPS(17513)：该扩展特征会触发 Cloudflare Managed Challenge
                { 21, Array.Empty<byte>() }                                             // padding
            };
        }
    }
}
