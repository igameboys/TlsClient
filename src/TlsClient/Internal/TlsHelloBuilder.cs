using System;
using System.Text;

namespace TlsClient.Internal
{
    /// <summary>
    /// TLS ClientHello 构造时共用的小工具（十六进制解析与 SNI 扩展编码）。
    /// </summary>
    internal static class TlsHelloBuilder
    {
        /// <summary>
        /// 把十六进制字符串解析为字节数组（每两个字符一个字节）。
        /// </summary>
        public static byte[] ParseHex(string hexString)
        {
            byte[] bytes = new byte[hexString.Length / 2];
            for (int i = 0; i < bytes.Length; i++)
                bytes[i] = Convert.ToByte(hexString.Substring(i * 2, 2), 16);
            return bytes;
        }

        /// <summary>
        /// 构造 server_name（SNI）扩展的完整数据部分：2 字节列表长度 + 1 字节名称类型 + 2 字节域名长度 + 域名字节。
        /// </summary>
        public static byte[] BuildServerNameExtension(string host)
        {
            byte[] name = Encoding.ASCII.GetBytes(host);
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
