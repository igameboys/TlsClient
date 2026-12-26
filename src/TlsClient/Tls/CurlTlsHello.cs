using BouncyCastleOrdered.Tls;
using BouncyCastleOrdered.Tls.Crypto;
using System;
using System.Collections.Generic;
using TlsClient.Internal;

namespace TlsClient.Tls
{
    /// <summary>
    /// 对齐 curl.exe（Windows Schannel）的 TLS 1.2 ClientHello 指纹：
    /// 21 个密码套件（固定顺序）+ 8 个扩展（固定顺序和原始字节），不带 TLS 1.3 的 key_share / supported_versions。
    /// 常量来自对 curl.exe 实际握手的抓包；改动任意一项都可能被 Cloudflare 断开连接。
    /// </summary>
    internal sealed class CurlTlsHello : BrowserTlsHello
    {
        private static readonly ProtocolVersion[] Versions = { ProtocolVersion.TLSv12 };
        private static readonly int[] CipherSuites =
        {
            0xC02C, 0xC02B, 0xC030, 0xC02F, 0x009F, 0x009E, 0xC024, 0xC023,
            0xC028, 0xC027, 0xC00A, 0xC009, 0xC014, 0xC013, 0x009D, 0x009C,
            0x003D, 0x003C, 0x0035, 0x002F, 0x000A
        };

        private static readonly byte[] ExtSupportedGroups = TlsHelloBuilder.ParseHex("0006001D00170018");
        private static readonly byte[] ExtEcPointFormats = TlsHelloBuilder.ParseHex("0100");
        private static readonly byte[] ExtSignatureAlgorithms = TlsHelloBuilder.ParseHex("0012040105010201040305030203020206010603");
        private static readonly byte[] ExtAlpn = TlsHelloBuilder.ParseHex("000908687474702f312e31");
        private static readonly byte[] ExtRenegotiationInfo = { 0x00 };

        /// <summary>构造 curl 指纹客户端；validateCertificate 为 true 时启用严格证书校验。</summary>
        public CurlTlsHello(TlsCrypto crypto, string host, bool validateCertificate = false)
            : base(crypto, host, validateCertificate)
        {
        }

        /// <summary>精确控制 curl.exe 抓包中的扩展顺序，避免 BouncyCastle 将零长度扩展提前。</summary>
        public override int[] ClientHelloExtensionOrder => new[] { 0, 10, 11, 13, 35, 16, 23, 65281 };

        /// <summary>只提供 TLS 1.2。</summary>
        public override ProtocolVersion[] GetProtocolVersions()
        {
            return (ProtocolVersion[])Versions.Clone();
        }

        /// <summary>curl.exe 抓包中的 21 个密码套件，顺序固定。</summary>
        public override int[] GetCipherSuites()
        {
            return (int[])CipherSuites.Clone();
        }

        /// <summary>curl.exe 的 8 个扩展，顺序和内容均保持原始抓包值。</summary>
        public override IDictionary<int, byte[]> GetClientExtensions()
        {
            return new Dictionary<int, byte[]>
            {
                { 0, TlsHelloBuilder.BuildServerNameExtension(Host) },    // server_name
                { 10, ExtSupportedGroups },                               // supported_groups
                { 11, ExtEcPointFormats },                                // ec_point_formats: uncompressed
                { 13, ExtSignatureAlgorithms },                           // signature_algorithms
                { 35, Array.Empty<byte>() },                              // session_ticket
                { 16, ExtAlpn },                                          // ALPN: http/1.1
                { 23, Array.Empty<byte>() },                              // extended_master_secret
                { 65281, ExtRenegotiationInfo }                           // renegotiation_info
            };
        }
    }
}
