using Org.BouncyCastle.Tls;
using Org.BouncyCastle.Tls.Crypto;
using System;
using System.Collections.Generic;
using TlsClient.Internal;

namespace TlsClient.Tls
{
    /// <summary>
    /// Chrome 120 的 TLS 1.3 ClientHello 指纹（JA3: 771,4865-4866-4867-49195-49199-49196-49200-52393-52392-49171-49172-156-157-47-53,0-23-65281-10-11-35-16-5-13-18-51-45-43-27-17513-21,29-23-24,0）。
    /// 扩展顺序与 Chrome 一致，ALPN 为 h2, http/1.1，配合 HTTP/2 使用。
    /// </summary>
    internal sealed class ChromeTlsHello : BrowserTlsHello
    {
        public ChromeTlsHello(TlsCrypto crypto, string host) : base(crypto, host)
        {
        }

        /// <summary>支持 TLS 1.3 与 TLS 1.2。</summary>
        public override ProtocolVersion[] GetProtocolVersions()
        {
            return new[] { ProtocolVersion.TLSv13, ProtocolVersion.TLSv12 };
        }

        /// <summary>Chrome JA3 中的 15 个密码套件，顺序固定。</summary>
        public override int[] GetCipherSuites()
        {
            return new[]
            {
                0x1301, 0x1302, 0x1303,
                0xC02B, 0xC02F, 0xC02C, 0xC030, 0xCCA9, 0xCCA8,
                0xC013, 0xC014, 0x009C, 0x009D, 0x002F, 0x0035
            };
        }

        /// <summary>Chrome 首轮 key_share 只携带 x25519。</summary>
        public override IList<int> GetEarlyKeyShareGroups()
        {
            return new List<int> { NamedGroup.x25519 };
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
                { 65281, new byte[] { 0x00 } },                                         // renegotiation_info
                { 10, TlsHelloBuilder.ParseHex("0006001d00170018") },                   // supported_groups: x25519, secp256r1, secp384r1
                { 11, TlsHelloBuilder.ParseHex("0100") },                               // ec_point_formats: uncompressed
                { 35, Array.Empty<byte>() },                                            // session_ticket
                { 16, TlsHelloBuilder.ParseHex("000c02683208687474702f312e31") },       // ALPN: h2, http/1.1
                { 5, TlsHelloBuilder.ParseHex("0100000000") },                          // status_request: ocsp
                { 13, TlsHelloBuilder.ParseHex("001004030804040105030805050108060601") }, // signature_algorithms
                { 18, Array.Empty<byte>() },                                            // signed_certificate_timestamp
                { 51, Array.Empty<byte>() },                                            // key_share（占位）
                { 45, TlsHelloBuilder.ParseHex("0101") },                               // psk_key_exchange_modes: psk_dhe_ke
                { 43, Array.Empty<byte>() },                                            // supported_versions（占位）
                // 不发送 compress_certificate(27)：BouncyCastle 2.7 与部分服务端组合下会导致握手异常
                { 17513, TlsHelloBuilder.ParseHex("0003026832") },                      // application_settings(ALPS): h2
                { 21, Array.Empty<byte>() }                                             // padding
            };
        }
    }
}
