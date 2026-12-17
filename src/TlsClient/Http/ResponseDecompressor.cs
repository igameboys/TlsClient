using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
#if NETSTANDARD2_0 || NET472
using BrotliStream = BrotliSharpLib.BrotliStream;
#else
using BrotliStream = System.IO.Compression.BrotliStream;
#endif

namespace TlsClient.Http
{
    /// <summary>
    /// 按响应头 Content-Encoding 解压响应体，支持 gzip / deflate / br。
    /// </summary>
    internal static class ResponseDecompressor
    {
        public static byte[] Decompress(byte[] data, IReadOnlyDictionary<string, string> headers)
        {
            string contentEncoding;
            if (!headers.TryGetValue("Content-Encoding", out contentEncoding) || string.IsNullOrWhiteSpace(contentEncoding))
                return data;

            string encoding = contentEncoding.Trim().ToLowerInvariant();
            if (encoding == "identity")
                return data;
            if (encoding == "gzip" || encoding == "x-gzip")
                return ReadAll(new GZipStream(new MemoryStream(data), CompressionMode.Decompress));
            if (encoding == "deflate")
                return DecompressDeflate(data);
            if (encoding == "br")
                return ReadAll(new BrotliStream(new MemoryStream(data), CompressionMode.Decompress));
            throw new System.NotSupportedException("不支持的 Content-Encoding: " + contentEncoding);
        }

        private static byte[] DecompressDeflate(byte[] data)
        {
            // 先按原始 deflate 解；失败再按 RFC 1950 的 zlib 包装（跳过 2 字节头）解
            try
            {
                return ReadAll(new DeflateStream(new MemoryStream(data), CompressionMode.Decompress));
            }
            catch (InvalidDataException)
            {
                if (data.Length <= 2)
                    throw;
                using (var stream = new MemoryStream(data, 2, data.Length - 2))
                using (var deflate = new DeflateStream(stream, CompressionMode.Decompress))
                    return ReadAll(deflate);
            }
        }

        private static byte[] ReadAll(Stream stream)
        {
            using (stream)
            using (var output = new MemoryStream())
            {
                stream.CopyTo(output);
                return output.ToArray();
            }
        }
    }
}
