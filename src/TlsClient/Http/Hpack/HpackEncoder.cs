using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace TlsClient.Http.Hpack
{
    /// <summary>
    /// 请求侧 HPACK 编码器：只使用静态表索引和“不索引字面量”，不写动态表。
    /// </summary>
    internal static class HpackEncoder
    {
        /// <summary>
        /// 编码请求头块：伪头按传入的浏览器顺序输出，随后是普通请求头。
        /// </summary>
        public static byte[] EncodeRequest(Uri uri, IReadOnlyList<KeyValuePair<string, string>> headers, string[] pseudoHeaderOrder)
        {
            using (var stream = new MemoryStream())
            {
                EncodePseudoHeaders(stream, uri, pseudoHeaderOrder);
                EncodeRegularHeaders(stream, headers);
                return stream.ToArray();
            }
        }

        private static void EncodePseudoHeaders(Stream stream, Uri uri, string[] pseudoHeaderOrder)
        {
            foreach (string name in pseudoHeaderOrder)
                EncodePseudoHeader(stream, uri, name);
        }

        private static void EncodePseudoHeader(Stream stream, Uri uri, string name)
        {
            switch (name)
            {
                case ":method":
                    stream.WriteByte(0x82); // GET（静态表索引 2）
                    break;
                case ":scheme":
                    stream.WriteByte(0x87); // https（静态表索引 7）
                    break;
                case ":path":
                    string path = string.IsNullOrEmpty(uri.PathAndQuery) ? "/" : uri.PathAndQuery;
                    if (path == "/")
                        stream.WriteByte(0x84); // /（静态表索引 4）
                    else
                        EncodeLiteralWithoutIndexing(stream, 4, path);
                    break;
                case ":authority":
                    EncodeLiteralWithoutIndexing(stream, 1, uri.Authority);
                    break;
            }
        }

        private static void EncodeRegularHeaders(Stream stream, IReadOnlyList<KeyValuePair<string, string>> headers)
        {
            if (headers == null)
                return;
            foreach (var header in headers)
                EncodeHeader(stream, header.Key.ToLowerInvariant(), header.Value);
        }

        private static void EncodeHeader(Stream stream, string name, string value)
        {
            if (IsForbiddenHeader(name, value))
                return;
            int nameIndex = HpackStaticTable.FindNameIndex(name);
            if (nameIndex > 0)
            {
                EncodeLiteralWithoutIndexing(stream, nameIndex, value);
                return;
            }
            stream.WriteByte(0x00);
            EncodeString(stream, name);
            EncodeString(stream, value);
        }

        private static bool IsForbiddenHeader(string name, string value)
        {
            switch (name)
            {
                case "host":
                case "connection":
                case "keep-alive":
                case "proxy-connection":
                case "transfer-encoding":
                case "upgrade":
                    return true;
                case "te":
                    return !string.Equals(value, "trailers", StringComparison.OrdinalIgnoreCase);
                default:
                    return name.StartsWith(":");
            }
        }

        private static void EncodeLiteralWithoutIndexing(Stream stream, int nameIndex, string value)
        {
            EncodeInteger(stream, 0x00, 4, nameIndex);
            EncodeString(stream, value);
        }

        private static void EncodeString(Stream stream, string value)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(value ?? "");
            if (bytes.Length < 127)
                stream.WriteByte((byte)bytes.Length);
            else
                EncodeInteger(stream, 0x00, 7, bytes.Length);
            stream.Write(bytes, 0, bytes.Length);
        }

        private static void EncodeInteger(Stream stream, int prefixValue, int prefixBits, int value)
        {
            int max = (1 << prefixBits) - 1;
            if (value < max)
            {
                stream.WriteByte((byte)(prefixValue | value));
                return;
            }
            stream.WriteByte((byte)(prefixValue | max));
            value -= max;
            while (value >= 128)
            {
                stream.WriteByte((byte)((value & 0x7F) | 0x80));
                value >>= 7;
            }
            stream.WriteByte((byte)value);
        }
    }
}
