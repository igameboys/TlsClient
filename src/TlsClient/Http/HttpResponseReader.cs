using Org.BouncyCastle.Tls;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace TlsClient.Http
{
    /// <summary>
    /// 从 TLS 连接读取一个完整 HTTP/1.1 响应：先读响应头，再按 chunked 或 Content-Length 解码响应体，
    /// 并按 Content-Encoding 解压。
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
            byte[] decompressed = ResponseDecompressor.Decompress(bodyBytes, headers);
            return new HttpResponse(statusCode, reasonPhrase, headers, Encoding.UTF8.GetString(decompressed));
        }

        private HttpResponse ReadResponse()
        {
            string[] headerLines = ReadHeaderLines();
            int statusCode;
            string reasonPhrase;
            ParseStatusLine(headerLines[0], out statusCode, out reasonPhrase);
            IReadOnlyDictionary<string, string> headers = ParseHeaders(headerLines);
            byte[] bodyBytes = IsChunked(headers) ? ReadChunkedBody() : ReadPlainBody(ContentLength(headers));
            return CreateResponse(statusCode, reasonPhrase, headers, bodyBytes);
        }

        // ---------- 响应头 ----------

        private string[] ReadHeaderLines()
        {
            int end;
            while ((end = FindHeaderEnd()) < 0)
                FillOrThrow("连接提前关闭，没有收到完整响应头");
            string headerText = Encoding.ASCII.GetString(_buffer, 0, end);
            _position = end + 4;
            return headerText.Split(new[] { "\r\n" }, StringSplitOptions.None);
        }

        private static void ParseStatusLine(string line, out int statusCode, out string reasonPhrase)
        {
            string[] parts = line.Split(new[] { ' ' }, 3);
            statusCode = int.Parse(parts[1]);
            reasonPhrase = parts.Length > 2 ? parts[2] : "";
        }

        private static IReadOnlyDictionary<string, string> ParseHeaders(string[] headerLines)
        {
            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in headerLines.Skip(1))
            {
                int index = line.IndexOf(':');
                if (index <= 0)
                    continue;
                string key = line.Substring(0, index).Trim();
                string value = line.Substring(index + 1).Trim();
                // 同名响应头（如多个 Set-Cookie）用逗号拼接保留
                HttpHeaderUtility.Append(headers, key, value);
            }
            return headers;
        }

        private static bool IsChunked(IReadOnlyDictionary<string, string> headers)
        {
            string transferEncoding;
            return headers.TryGetValue("Transfer-Encoding", out transferEncoding)
                && transferEncoding.IndexOf("chunked", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static int ContentLength(IReadOnlyDictionary<string, string> headers)
        {
            string contentLength;
            int length;
            return headers.TryGetValue("Content-Length", out contentLength) && int.TryParse(contentLength, out length)
                ? length
                : -1;
        }

        // ---------- 响应体 ----------

        /// <summary>chunk 格式：十六进制长度 + CRLF + 数据 + CRLF；长度为 0 表示结束。</summary>
        private byte[] ReadChunkedBody()
        {
            var body = new MemoryStream();
            while (true)
            {
                int size = ReadChunkSize();
                if (size == 0)
                    break;
                EnsureAvailable(size + 2, "chunk 数据不完整");
                body.Write(_buffer, _position, size);
                _position += size + 2;
            }
            return body.ToArray();
        }

        private int ReadChunkSize()
        {
            int lineEnd;
            while ((lineEnd = FindCrlf()) < 0)
                FillOrThrow("chunk 长度行不完整");
            string sizeText = Encoding.ASCII.GetString(_buffer, _position, lineEnd - _position).Split(';')[0].Trim();
            _position = lineEnd + 2;
            return Convert.ToInt32(sizeText, 16);
        }

        private byte[] ReadPlainBody(int contentLength)
        {
            var body = new MemoryStream();
            while (true)
            {
                WriteAvailableTo(body);
                if (contentLength >= 0 && body.Length >= contentLength)
                    break;
                if (!Fill())
                    break;
            }
            if (contentLength >= 0 && body.Length < contentLength)
                throw new IOException("响应体不完整");
            return body.ToArray();
        }

        private void WriteAvailableTo(MemoryStream body)
        {
            int available = _count - _position;
            if (available <= 0)
                return;
            body.Write(_buffer, _position, available);
            _position = _count;
        }

        // ---------- 缓冲与读取 ----------

        private bool Fill()
        {
            int read = _protocol.ReadApplicationData(_temp, 0, _temp.Length);
            if (read <= 0)
                return false;
            Append(_temp, read);
            return true;
        }

        private void FillOrThrow(string errorMessage)
        {
            if (!Fill())
                throw new IOException(errorMessage);
        }

        private void EnsureAvailable(int requiredBytes, string errorMessage)
        {
            while (_count - _position < requiredBytes)
                FillOrThrow(errorMessage);
        }

        private void Append(byte[] data, int count)
        {
            if (_count + count > _buffer.Length)
                Array.Resize(ref _buffer, Math.Max(_buffer.Length * 2, _count + count));
            Buffer.BlockCopy(data, 0, _buffer, _count, count);
            _count += count;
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
