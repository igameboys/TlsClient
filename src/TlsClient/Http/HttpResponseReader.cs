using BouncyCastleOrdered.Tls;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace TlsClient.Http
{
    /// <summary>
    /// 从 TLS 连接读取一个完整 HTTP/1.1 响应：先读响应头，再以流式方式按 chunked 或 Content-Length
    /// 解码并解压响应体，避免保存整份压缩副本。
    /// </summary>
    internal sealed class HttpResponseReader
    {
        private readonly TlsClientProtocol _protocol;
        private readonly byte[] _temp = new byte[8192];
        private byte[] _buffer = new byte[16384];
        private int _count;
        private int _position;

        private HttpResponseReader(TlsClientProtocol protocol)
        {
            _protocol = protocol;
        }

        /// <summary>读取并解析一个 HTTP/1.1 响应。</summary>
        public static HttpResponse Read(TlsClientProtocol protocol)
        {
            return new HttpResponseReader(protocol).ReadResponse();
        }

        /// <summary>由状态码、响应头和原始响应体构造 HttpResponse（HTTP/2 也复用此方法解压）。</summary>
        internal static HttpResponse CreateResponse(int statusCode, string reasonPhrase, IReadOnlyDictionary<string, string> headers, byte[] bodyBytes)
        {
            return CreateResponse(statusCode, reasonPhrase, headers, bodyBytes, bodyBytes.Length, null);
        }

        /// <summary>由状态码、响应头和原始响应体片段构造 HttpResponse。</summary>
        internal static HttpResponse CreateResponse(
            int statusCode,
            string reasonPhrase,
            IReadOnlyDictionary<string, string> headers,
            byte[] bodyBytes,
            int bodyLength,
            IReadOnlyList<string> setCookieHeaders)
        {
            byte[] decompressed = ResponseDecompressor.Decompress(bodyBytes, bodyLength, headers);
            return new HttpResponse(statusCode, reasonPhrase, headers, Encoding.UTF8.GetString(decompressed), null, setCookieHeaders);
        }

        private HttpResponse ReadResponse()
        {
            string[] headerLines = ReadHeaderLines();
            int statusCode;
            string reasonPhrase;
            ParseStatusLine(headerLines[0], out statusCode, out reasonPhrase);
            List<string> setCookieHeaders;
            IReadOnlyDictionary<string, string> headers = ParseHeaders(headerLines, out setCookieHeaders);
            byte[] decompressed = ReadDecompressedBody(headers);
            return new HttpResponse(statusCode, reasonPhrase, headers, Encoding.UTF8.GetString(decompressed), null, setCookieHeaders);
        }

        // ---------- 响应头 ----------

        private string[] ReadHeaderLines()
        {
            int end;
            while ((end = FindHeaderEnd()) < 0)
                FillOrThrow("连接提前关闭，没有收到完整响应头");
            string headerText = Encoding.UTF8.GetString(_buffer, 0, end);
            _position = end + 4;
            return headerText.Split(new[] { "\r\n" }, StringSplitOptions.None);
        }

        private static void ParseStatusLine(string line, out int statusCode, out string reasonPhrase)
        {
            string[] parts = line.Split(new[] { ' ' }, 3);
            int code;
            if (parts.Length < 2 || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out code))
                throw new IOException("HTTP 状态行无效: " + line);
            statusCode = code;
            reasonPhrase = parts.Length > 2 ? parts[2] : "";
        }

        private static IReadOnlyDictionary<string, string> ParseHeaders(string[] headerLines, out List<string> setCookieHeaders)
        {
            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            setCookieHeaders = new List<string>();
            for (int i = 1; i < headerLines.Length; i++)
            {
                string line = headerLines[i];
                int index = line.IndexOf(':');
                if (index <= 0)
                    continue;
                string key = line.Substring(0, index).Trim();
                string value = line.Substring(index + 1).Trim();
                HttpHeaderUtility.Append(headers, setCookieHeaders, key, value);
            }
            if (setCookieHeaders.Count == 0)
                setCookieHeaders = null;
            return headers;
        }

        private static bool IsChunked(IReadOnlyDictionary<string, string> headers)
        {
            string transferEncoding;
            return headers.TryGetValue("Transfer-Encoding", out transferEncoding)
                && transferEncoding.IndexOf("chunked", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static long ContentLength(IReadOnlyDictionary<string, string> headers)
        {
            string contentLength;
            long length;
            return headers.TryGetValue("Content-Length", out contentLength)
                && long.TryParse(contentLength, NumberStyles.Integer, CultureInfo.InvariantCulture, out length)
                && length >= 0
                ? length
                : -1;
        }

        // ---------- 响应体 ----------

        private byte[] ReadDecompressedBody(IReadOnlyDictionary<string, string> headers)
        {
            long contentLength = ContentLength(headers);
            using (Stream body = IsChunked(headers)
                ? (Stream)new ChunkedStream(this)
                : new PlainStream(this, contentLength))
            using (Stream decompressed = ResponseDecompressor.CreateDecompressionStream(body, headers))
            using (var output = new MemoryStream(GetInitialCapacity(contentLength)))
            {
                decompressed.CopyTo(output);
                return output.ToArray();
            }
        }

        private static int GetInitialCapacity(long contentLength)
        {
            if (contentLength < 0)
                return 16384;
            return (int)Math.Min(contentLength, 1024 * 1024);
        }

        /// <summary>按 Content-Length（或连接关闭）读取原始响应体的只读流。</summary>
        private sealed class PlainStream : Stream
        {
            private readonly HttpResponseReader _reader;
            private long _remaining;

            public PlainStream(HttpResponseReader reader, long contentLength)
            {
                _reader = reader;
                _remaining = contentLength;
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
                if (_remaining == 0)
                    return 0;
                if (_remaining > 0 && count > _remaining)
                    count = (int)_remaining;
                if (_reader.Available == 0 && !_reader.Fill())
                {
                    if (_remaining > 0)
                        throw new IOException("响应体不完整");
                    return 0;
                }
                int toCopy = Math.Min(count, _reader.Available);
                Buffer.BlockCopy(_reader._buffer, _reader._position, buffer, offset, toCopy);
                _reader._position += toCopy;
                if (_remaining > 0)
                    _remaining -= toCopy;
                return toCopy;
            }

            public override void Flush() { }
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        }

        /// <summary>逐块解码 chunked 传输编码的只读流，不要求整个 chunk 同时进入缓冲。</summary>
        private sealed class ChunkedStream : Stream
        {
            private readonly HttpResponseReader _reader;
            private int _chunkRemaining;
            private bool _finished;

            public ChunkedStream(HttpResponseReader reader)
            {
                _reader = reader;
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
                if (_finished)
                    return 0;
                if (_chunkRemaining == 0)
                {
                    int size = _reader.ReadChunkSize();
                    if (size == 0)
                    {
                        _finished = true;
                        _reader.SkipOptionalCrlf();
                        return 0;
                    }
                    _chunkRemaining = size;
                }
                int toCopy = Math.Min(count, _chunkRemaining);
                // 业务规则：只拷贝当前已缓冲字节，避免调用方的大缓冲区迫使内部缓冲无谓扩容
                if (_reader.Available == 0)
                    _reader.FillOrThrow("chunk 数据不完整");
                toCopy = Math.Min(toCopy, _reader.Available);
                Buffer.BlockCopy(_reader._buffer, _reader._position, buffer, offset, toCopy);
                _reader._position += toCopy;
                _chunkRemaining -= toCopy;
                if (_chunkRemaining == 0)
                    _reader.SkipExact(2, "chunk 尾部缺少 CRLF");
                return toCopy;
            }

            public override void Flush() { }
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        }

        // ---------- 缓冲与读取 ----------

        private int Available => _count - _position;

        private bool Fill()
        {
            int read = _protocol.ReadApplicationData(_temp, 0, _temp.Length);
            if (read <= 0)
                return false;
            if (_position == _count)
            {
                _position = 0;
                _count = 0;
            }
            else if (_count + read > _buffer.Length)
            {
                Compact();
            }
            Append(_temp, read);
            return true;
        }

        private void FillOrThrow(string errorMessage)
        {
            if (!Fill())
                throw new IOException(errorMessage);
        }

        private void Compact()
        {
            int remaining = _count - _position;
            if (remaining > 0 && _position > 0)
                Buffer.BlockCopy(_buffer, _position, _buffer, 0, remaining);
            _position = 0;
            _count = remaining;
        }

        private void Append(byte[] data, int count)
        {
            if (_count + count > _buffer.Length)
            {
                Compact();
                if (_count + count > _buffer.Length)
                    Array.Resize(ref _buffer, Math.Max(_buffer.Length * 2, _count + count));
            }
            Buffer.BlockCopy(data, 0, _buffer, _count, count);
            _count += count;
        }

        private int ReadChunkSize()
        {
            int lineEnd;
            while ((lineEnd = FindCrlf()) < 0)
                FillOrThrow("chunk 长度行不完整");
            string sizeText = Encoding.ASCII.GetString(_buffer, _position, lineEnd - _position).Split(';')[0].Trim();
            int size;
            if (!int.TryParse(sizeText, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out size) || size < 0)
                throw new IOException("chunk 长度无效: " + sizeText);
            _position = lineEnd + 2;
            return size;
        }

        private void SkipExact(int count, string errorMessage)
        {
            while (Available < count)
                FillOrThrow(errorMessage);
            _position += count;
        }

        private void SkipOptionalCrlf()
        {
            while (Available < 2)
            {
                if (!Fill())
                    return;
            }
            if (_buffer[_position] == (byte)'\r' && _buffer[_position + 1] == (byte)'\n')
                _position += 2;
        }

        private int FindHeaderEnd()
        {
            for (int i = _position; i + 3 < _count; i++)
            {
                if (_buffer[i] == (byte)'\r' && _buffer[i + 1] == (byte)'\n'
                    && _buffer[i + 2] == (byte)'\r' && _buffer[i + 3] == (byte)'\n')
                    return i;
            }
            return -1;
        }

        private int FindCrlf()
        {
            for (int i = _position; i + 1 < _count; i++)
            {
                if (_buffer[i] == (byte)'\r' && _buffer[i + 1] == (byte)'\n')
                    return i;
            }
            return -1;
        }
    }
}
