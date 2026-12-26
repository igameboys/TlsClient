using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using TlsClient.Http;
using TlsClient.Http.Hpack;
using Xunit;

namespace TlsClient.Tests
{
    /// <summary>验证 HPACK、Huffman 与响应解压等纯协议编解码逻辑。</summary>
    public sealed class ProtocolCodecTests
    {
        [Fact]
        public void Hpack_EncodeAndDecode_RoundTrip()
        {
            var uri = new Uri("https://example.com/api/v1?q=中文");
            var headers = new List<KeyValuePair<string, string>>
            {
                new("user-agent", "TlsClient-Test"),
                new("x-long", new string('A', 130))
            };

            byte[] block = HpackEncoder.EncodeRequest(uri, headers,
                new[] { ":method", ":path", ":authority", ":scheme" });
            var decoded = new HpackDecoder().Decode(block);

            // 4 个伪头 + 2 个普通请求头
            Assert.Equal(6, decoded.Count);
            Assert.Equal(new KeyValuePair<string, string>(":method", "GET"), decoded[0]);
            // HTTP/2 :path 必须为 ASCII，Uri.PathAndQuery 已将中文查询参数做百分号编码
            Assert.Equal(new KeyValuePair<string, string>(":path", "/api/v1?q=%E4%B8%AD%E6%96%87"), decoded[1]);
            Assert.Contains(decoded, h => h.Value == new string('A', 130));
        }

        [Fact]
        public void HuffmanDecoder_RejectsInvalidPadding()
        {
            // 0x00 对应 5 位码字 00000，尾部补位不全为 1，属于非法 padding
            Assert.Throws<IOException>(() => HuffmanDecoder.Decode(new byte[] { 0x00 }));
        }

        [Fact]
        public void Decompressor_HandlesGzip()
        {
            var headers = new Dictionary<string, string> { ["Content-Encoding"] = "gzip" };
            byte[] compressed = CompressWithGzip("hello gzip");

            string body = Encoding.UTF8.GetString(ResponseDecompressor.Decompress(compressed, headers));

            Assert.Equal("hello gzip", body);
        }

        [Fact]
        public void Decompressor_HandlesRawDeflate()
        {
            var headers = new Dictionary<string, string> { ["Content-Encoding"] = "deflate" };
            byte[] compressed = CompressWithDeflate("hello deflate");

            string body = Encoding.UTF8.GetString(ResponseDecompressor.Decompress(compressed, headers));

            Assert.Equal("hello deflate", body);
        }

        [Fact]
        public void Decompressor_HandlesZlibDeflate()
        {
            var headers = new Dictionary<string, string> { ["Content-Encoding"] = "deflate" };
            byte[] compressed = CompressWithZlib("hello zlib");

            string body = Encoding.UTF8.GetString(ResponseDecompressor.Decompress(compressed, headers));

            Assert.Equal("hello zlib", body);
        }

        [Fact]
        public void Decompressor_HandlesBrotli()
        {
            var headers = new Dictionary<string, string> { ["Content-Encoding"] = "br" };
            byte[] source = Encoding.UTF8.GetBytes("hello brotli");
            byte[] compressed;
            using (var output = new MemoryStream())
            {
                using (var brotli = new BrotliStream(output, CompressionMode.Compress, true))
                    brotli.Write(source, 0, source.Length);
                compressed = output.ToArray();
            }

            string body = Encoding.UTF8.GetString(ResponseDecompressor.Decompress(compressed, headers));

            Assert.Equal("hello brotli", body);
        }

        private static byte[] CompressWithGzip(string text)
        {
            byte[] source = Encoding.UTF8.GetBytes(text);
            using (var output = new MemoryStream())
            {
                using (var gzip = new GZipStream(output, CompressionMode.Compress, true))
                    gzip.Write(source, 0, source.Length);
                return output.ToArray();
            }
        }

        private static byte[] CompressWithDeflate(string text)
        {
            byte[] source = Encoding.UTF8.GetBytes(text);
            using (var output = new MemoryStream())
            {
                using (var deflate = new DeflateStream(output, CompressionMode.Compress, true))
                    deflate.Write(source, 0, source.Length);
                return output.ToArray();
            }
        }

        /// <summary>构造 RFC 1950 zlib 格式（2 字节头 + raw deflate + 4 字节 Adler32）。</summary>
        private static byte[] CompressWithZlib(string text)
        {
            byte[] source = Encoding.UTF8.GetBytes(text);
            using (var output = new MemoryStream())
            {
                output.WriteByte(0x78);
                output.WriteByte(0x9C);
                using (var deflate = new DeflateStream(output, CompressionMode.Compress, true))
                    deflate.Write(source, 0, source.Length);
                uint adler = ComputeAdler32(source);
                output.WriteByte((byte)(adler >> 24));
                output.WriteByte((byte)(adler >> 16));
                output.WriteByte((byte)(adler >> 8));
                output.WriteByte((byte)adler);
                return output.ToArray();
            }
        }

        private static uint ComputeAdler32(byte[] data)
        {
            uint a = 1, b = 0;
            foreach (byte value in data)
            {
                a = (a + value) % 65521;
                b = (b + a) % 65521;
            }
            return (b << 16) | a;
        }
    }
}
