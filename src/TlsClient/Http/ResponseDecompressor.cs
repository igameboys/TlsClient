using System;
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
    /// 提供流式入口以支持边读取边解压，避免保留整份压缩副本。
    /// </summary>
    internal static class ResponseDecompressor
    {
        public static byte[] Decompress(byte[] data, IReadOnlyDictionary<string, string> headers)
        {
            return Decompress(data, data.Length, headers);
        }

        public static byte[] Decompress(byte[] data, int length, IReadOnlyDictionary<string, string> headers)
        {
            using (var input = new MemoryStream(data, 0, length, false))
            using (Stream decompressed = CreateDecompressionStream(input, headers))
            using (var output = new MemoryStream())
            {
                decompressed.CopyTo(output);
                return output.ToArray();
            }
        }

        /// <summary>根据 Content-Encoding 包装解压流；无需解压时直接返回输入流。</summary>
        public static Stream CreateDecompressionStream(Stream input, IReadOnlyDictionary<string, string> headers)
        {
            string contentEncoding;
            if (headers == null || !headers.TryGetValue("Content-Encoding", out contentEncoding) || string.IsNullOrWhiteSpace(contentEncoding))
                return input;

            string encoding = contentEncoding.Trim().ToLowerInvariant();
            if (encoding == "identity")
                return input;
            if (encoding == "gzip" || encoding == "x-gzip")
                return new GZipStream(input, CompressionMode.Decompress);
            if (encoding == "deflate")
                return CreateDeflateStream(input);
            if (encoding == "br")
                return new BrotliStream(input, CompressionMode.Decompress);
            throw new NotSupportedException("不支持的 Content-Encoding: " + contentEncoding);
        }

        /// <summary>先检测 RFC 1950 zlib 头再区分 zlib / raw deflate，避免异常重试与误解码。</summary>
        private static Stream CreateDeflateStream(Stream input)
        {
            int first = input.ReadByte();
            if (first < 0)
                return new MemoryStream(Array.Empty<byte>(), false);
            int second = input.ReadByte();
            if (second < 0)
                throw new InvalidDataException("不完整的 deflate 数据");

            bool isZlib = (first & 0x0F) == 8
                && (first >> 4) <= 7
                && (((first << 8) + second) % 31) == 0;
            Stream deflateInput = isZlib ? input : new PrefixStream((byte)first, (byte)second, input);
            return new DeflateStream(deflateInput, CompressionMode.Decompress);
        }

        /// <summary>把已读取的 2 个字节重新放回读取流前面的只读流包装。</summary>
        private sealed class PrefixStream : Stream
        {
            private readonly byte[] _prefix;
            private readonly Stream _inner;
            private int _prefixOffset;

            public PrefixStream(byte first, byte second, Stream inner)
            {
                _prefix = new[] { first, second };
                _inner = inner;
            }

            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => false;
            public override long Length => throw new NotSupportedException();
            public override long Position
            {
                get => throw new NotSupportedException();
                set => throw new NotSupportedException();
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                if (_prefixOffset < _prefix.Length)
                {
                    int available = _prefix.Length - _prefixOffset;
                    int toCopy = Math.Min(count, available);
                    Buffer.BlockCopy(_prefix, _prefixOffset, buffer, offset, toCopy);
                    _prefixOffset += toCopy;
                    return toCopy;
                }
                return _inner.Read(buffer, offset, count);
            }

            public override void Flush() { }
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                    _inner.Dispose();
                base.Dispose(disposing);
            }
        }
    }
}
