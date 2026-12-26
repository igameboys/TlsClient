using System;
using System.Globalization;
using System.Net;
using System.Text;

namespace TlsClient.Internal
{
    /// <summary>
    /// TLS ClientHello 构造时共用的小工具（十六进制解析与 SNI 扩展编码）。
    /// </summary>
    internal static class TlsHelloBuilder
    {
        /// <summary>
        /// 把十六进制字符串解析为字节数组（每两个字符一个字节），不产生中间子串分配。
        /// </summary>
        public static byte[] ParseHex(string hexString)
        {
            if (hexString == null)
                throw new ArgumentNullException(nameof(hexString));
            if ((hexString.Length & 1) != 0)
                throw new ArgumentException("十六进制字符串长度必须为偶数", nameof(hexString));

            byte[] bytes = new byte[hexString.Length / 2];
            for (int i = 0; i < bytes.Length; i++)
                bytes[i] = (byte)((HexNibble(hexString[i * 2]) << 4) | HexNibble(hexString[i * 2 + 1]));
            return bytes;
        }

        private static int HexNibble(char c)
        {
            if (c >= '0' && c <= '9')
                return c - '0';
            if (c >= 'a' && c <= 'f')
                return c - 'a' + 10;
            if (c >= 'A' && c <= 'F')
                return c - 'A' + 10;
            throw new ArgumentException("非法十六进制字符: " + c);
        }

        /// <summary>把可能包含 Unicode 的主机名转换为 ASCII/punycode 形式；IP 地址与纯 ASCII 主机原样返回。</summary>
        /// <param name="host">目标主机名。</param>
        internal static string ToAsciiHost(string host)
        {
            if (string.IsNullOrEmpty(host) || IPAddress.TryParse(host, out _))
                return host;
            for (int i = 0; i < host.Length; i++)
            {
                // 业务规则：SNI、Host 与 CONNECT 只能携带 ASCII 域名，非 ASCII 必须按 IDNA 转 punycode
                if (host[i] > 127)
                    return new IdnMapping().GetAscii(host);
            }
            return host;
        }

        /// <summary>构造 server_name（SNI）扩展的完整数据部分：2 字节列表长度 + 1 字节名称类型 + 2 字节域名长度 + 域名字节。</summary>
        public static byte[] BuildServerNameExtension(string host)
        {
            byte[] name = Encoding.ASCII.GetBytes(ToAsciiHost(host));
            byte[] extension = new byte[2 + 1 + 2 + name.Length];
            extension[0] = (byte)((extension.Length - 2) >> 8);
            extension[1] = (byte)(extension.Length - 2);
            extension[2] = 0; // name_type = host_name
            extension[3] = (byte)(name.Length >> 8);
            extension[4] = (byte)name.Length;
            name.CopyTo(extension, 5);
            return extension;
        }
    }
}
