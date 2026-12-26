using BouncyCastleOrdered.Tls;
using BouncyCastleOrdered.Tls.Crypto;
using System;
using System.Collections.Generic;
using TlsClient.Internal;

namespace TlsClient.Tls
{
    /// <summary>
    /// Safari 16 的 TLS 1.3 ClientHello 指纹（扩展顺序：0-23-65281-10-11-16-5-13-18-51-45-43-27-21）。
    /// ALPN 为 h2, http/1.1，配合 HTTP/2 使用。
    /// </summary>
    internal sealed class SafariTlsHello : BrowserTlsHello
    {
        private static readonly ProtocolVersion[] Versions =
        {
            ProtocolVersion.TLSv13, ProtocolVersion.TLSv12,
            ProtocolVersion.TLSv11, ProtocolVersion.TLSv10
        };
        private static readonly int[] CipherSuites =
        {
            0x1301, 0x1302, 0x1303,
            0xC02C, 0xC02B, 0xCCA9, 0xC030, 0xC02F, 0xCCA8,
            0xC00A, 0xC009, 0xC014, 0xC013,
            0x009D, 0x009C, 0x0035, 0x002F,
            0xC008, 0xC012, 0x000A
        };
        private static readonly IList<int> KeyShareGroups = Array.AsReadOnly(new[] { NamedGroup.x25519 });

        private static readonly byte[] ExtSupportedGroups = TlsHelloBuilder.ParseHex("0008001d001700180019");
        private static readonly byte[] ExtEcPointFormats = TlsHelloBuilder.ParseHex("0100");
        private static readonly byte[] ExtAlpn = TlsHelloBuilder.ParseHex("000c02683208687474702f312e31");
        private static readonly byte[] ExtStatusRequest = TlsHelloBuilder.ParseHex("0100000000");
        private static readonly byte[] ExtSignatureAlgorithms = TlsHelloBuilder.ParseHex("00140403080404010503020308050501080606010201");
        private static readonly byte[] ExtPskKeyExchangeModes = TlsHelloBuilder.ParseHex("0101");
        private static readonly byte[] ExtCompressCertificate = TlsHelloBuilder.ParseHex("020001");
        private static readonly byte[] ExtRenegotiationInfo = { 0x00 };

        /// <summary>构造 Safari 指纹客户端；validateCertificate 为 true 时启用严格证书校验。</summary>
        public SafariTlsHello(TlsCrypto crypto, string host, bool validateCertificate = false)
            : base(crypto, host, validateCertificate)
        {
        }

        /// <summary>精确控制 Safari 16 的 ClientHello 扩展顺序，与注释中的扩展顺序一致。</summary>
        public override int[] ClientHelloExtensionOrder => new[]
        {
            0, 23, 65281, 10, 11, 16, 5, 13, 18, 51, 45, 43, 27, 21
        };

        /// <summary>支持 TLS 1.3 至 TLS 1.0。</summary>
        public override ProtocolVersion[] GetProtocolVersions()
        {
            return (ProtocolVersion[])Versions.Clone();
        }

        /// <summary>Safari 16 的密码套件列表，顺序固定。</summary>
        public override int[] GetCipherSuites()
        {
            return (int[])CipherSuites.Clone();
        }

        /// <summary>Safari 首轮 key_share 只携带 x25519。</summary>
        public override IList<int> GetEarlyKeyShareGroups()
        {
            return KeyShareGroups;
        }

        /// <summary>
        /// Safari 风格的扩展字典，键的插入顺序即 ClientHello 扩展顺序。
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
                { 16, ExtAlpn },                                                        // ALPN: h2, http/1.1
                { 5, ExtStatusRequest },                                                // status_request: ocsp
                { 13, ExtSignatureAlgorithms },                                         // signature_algorithms
                { 18, Array.Empty<byte>() },                                            // signed_certificate_timestamp
                { 51, Array.Empty<byte>() },                                            // key_share（占位）
                { 45, ExtPskKeyExchangeModes },                                         // psk_key_exchange_modes: psk_dhe_ke
                { 43, Array.Empty<byte>() },                                            // supported_versions（占位）
                { 27, ExtCompressCertificate },                                         // compress_certificate: zlib
                { 21, Array.Empty<byte>() }                                             // padding
            };
        }
    }
}
