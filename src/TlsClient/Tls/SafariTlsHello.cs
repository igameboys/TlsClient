using Org.BouncyCastle.Tls;
using Org.BouncyCastle.Tls.Crypto;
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
        public SafariTlsHello(TlsCrypto crypto, string host) : base(crypto, host)
        {
        }

        /// <summary>支持 TLS 1.3 至 TLS 1.0。</summary>
        public override ProtocolVersion[] GetProtocolVersions()
        {
            return new[]
            {
                ProtocolVersion.TLSv13, ProtocolVersion.TLSv12,
                ProtocolVersion.TLSv11, ProtocolVersion.TLSv10
            };
        }

        /// <summary>Safari 16 的密码套件列表，顺序固定。</summary>
        public override int[] GetCipherSuites()
        {
            return new[]
            {
                0x1301, 0x1302, 0x1303,
                0xC02C, 0xC02B, 0xCCA9, 0xC030, 0xC02F, 0xCCA8,
                0xC00A, 0xC009, 0xC014, 0xC013,
                0x009D, 0x009C, 0x0035, 0x002F,
                0xC008, 0xC012, 0x000A
            };
        }

        /// <summary>Safari 首轮 key_share 只携带 x25519。</summary>
        public override IList<int> GetEarlyKeyShareGroups()
        {
            return new List<int> { NamedGroup.x25519 };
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
                { 65281, new byte[] { 0x00 } },                                         // renegotiation_info
                { 10, TlsHelloBuilder.ParseHex("0008001d001700180019") },               // supported_groups: x25519, secp256r1/384/521
                { 11, TlsHelloBuilder.ParseHex("0100") },                               // ec_point_formats: uncompressed
                { 16, TlsHelloBuilder.ParseHex("000c02683208687474702f312e31") },       // ALPN: h2, http/1.1
                { 5, TlsHelloBuilder.ParseHex("0100000000") },                          // status_request: ocsp
                { 13, TlsHelloBuilder.ParseHex("00140403080404010503020308050501080606010201") }, // signature_algorithms
                { 18, Array.Empty<byte>() },                                            // signed_certificate_timestamp
                { 51, Array.Empty<byte>() },                                            // key_share（占位）
                { 45, TlsHelloBuilder.ParseHex("0101") },                               // psk_key_exchange_modes: psk_dhe_ke
                { 43, Array.Empty<byte>() },                                            // supported_versions（占位）
                { 27, TlsHelloBuilder.ParseHex("020001") },                             // compress_certificate: zlib
                { 21, Array.Empty<byte>() }                                             // padding
            };
        }
    }
}
