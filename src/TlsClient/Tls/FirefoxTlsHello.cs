using BouncyCastleOrdered.Tls;
using BouncyCastleOrdered.Tls.Crypto;
using System;
using System.Collections.Generic;
using TlsClient.Internal;

namespace TlsClient.Tls
{
    /// <summary>
    /// Firefox 146 的 TLS 1.3 ClientHello 指纹（JA3: 771,4865-4867-4866-49195-49199-52393-52392-49196-49200-49162-49161-49171-49172-51-57-47-53-10,0-23-65281-10-11-35-16-5-51-43-13-45-28-21,29-23-24-25-256-257,0）。
    /// 扩展顺序必须与 JA3 一致：supported_versions / key_share 先放占位扩展，由 BouncyCastle 原地覆盖内容，保证位置不变。
    /// ALPN 为 h2, http/1.1，配合 <see cref="Http.Http2Client"/> 发送 HTTP/2 请求。
    /// </summary>
    internal sealed class FirefoxTlsHello : BrowserTlsHello
    {
        private static readonly ProtocolVersion[] Versions = { ProtocolVersion.TLSv13, ProtocolVersion.TLSv12 };
        private static readonly int[] CipherSuites =
        {
            0x1301, 0x1303, 0x1302,
            0xC02B, 0xC02F, 0xCCA9, 0xCCA8, 0xC02C, 0xC030,
            0xC00A, 0xC009, 0xC013, 0xC014,
            0x0033, 0x0039, 0x002F, 0x0035, 0x000A
        };
        private static readonly IList<int> KeyShareGroups = Array.AsReadOnly(new[] { NamedGroup.x25519, NamedGroup.secp256r1 });

        private static readonly byte[] ExtSupportedGroups = TlsHelloBuilder.ParseHex("000c001d00170018001901000101");
        private static readonly byte[] ExtEcPointFormats = TlsHelloBuilder.ParseHex("0100");
        private static readonly byte[] ExtAlpn = TlsHelloBuilder.ParseHex("000c02683208687474702f312e31");
        private static readonly byte[] ExtStatusRequest = TlsHelloBuilder.ParseHex("0100000000");
        private static readonly byte[] ExtSignatureAlgorithms = TlsHelloBuilder.ParseHex("001604030503060308040805080604010501060102030201");
        private static readonly byte[] ExtPskKeyExchangeModes = TlsHelloBuilder.ParseHex("0101");
        private static readonly byte[] ExtRecordSizeLimit = TlsHelloBuilder.ParseHex("4001");
        private static readonly byte[] ExtRenegotiationInfo = { 0x00 };

        /// <summary>构造 Firefox 指纹客户端；validateCertificate 为 true 时启用严格证书校验。</summary>
        public FirefoxTlsHello(TlsCrypto crypto, string host, bool validateCertificate = false)
            : base(crypto, host, validateCertificate)
        {
        }

        /// <summary>精确控制 Firefox 146 的 ClientHello 扩展顺序，与 JA3 注释中的顺序一致。</summary>
        public override int[] ClientHelloExtensionOrder => new[]
        {
            0, 23, 65281, 10, 11, 35, 16, 5, 51, 43, 13, 45, 28, 21
        };

        /// <summary>支持 TLS 1.3 与 TLS 1.2。</summary>
        public override ProtocolVersion[] GetProtocolVersions()
        {
            return (ProtocolVersion[])Versions.Clone();
        }

        /// <summary>Firefox JA3 中的 18 个密码套件，顺序固定。</summary>
        public override int[] GetCipherSuites()
        {
            return (int[])CipherSuites.Clone();
        }

        /// <summary>key_share 首轮携带 x25519 与 secp256r1 两组密钥。</summary>
        public override IList<int> GetEarlyKeyShareGroups()
        {
            return KeyShareGroups;
        }

        /// <summary>
        /// 返回 Firefox 风格的扩展字典，键的插入顺序即 ClientHello 中的扩展顺序。
        /// key_share(51) 与 supported_versions(43) 使用空占位，BouncyCastle 会原地替换值而不改变顺序。
        /// </summary>
        public override IDictionary<int, byte[]> GetClientExtensions()
        {
            return new Dictionary<int, byte[]>
            {
                { 0, TlsHelloBuilder.BuildServerNameExtension(Host) },                  // server_name
                { 23, Array.Empty<byte>() },                                            // extended_master_secret
                { 65281, ExtRenegotiationInfo },                                        // renegotiation_info
                { 10, ExtSupportedGroups },                                             // supported_groups
                { 11, ExtEcPointFormats },                                              // ec_point_formats: uncompressed
                { 35, Array.Empty<byte>() },                                            // session_ticket
                { 16, ExtAlpn },                                                        // ALPN: h2, http/1.1
                { 5, ExtStatusRequest },                                                // status_request: ocsp
                { 51, Array.Empty<byte>() },                                            // key_share（占位，BouncyCastle 原地覆盖）
                { 43, Array.Empty<byte>() },                                            // supported_versions（占位，BouncyCastle 原地覆盖）
                { 13, ExtSignatureAlgorithms },                                         // signature_algorithms
                { 45, ExtPskKeyExchangeModes },                                         // psk_key_exchange_modes: psk_dhe_ke
                { 28, ExtRecordSizeLimit },                                             // record_size_limit: 16385
                { 21, Array.Empty<byte>() }                                             // padding
            };
        }
    }
}
