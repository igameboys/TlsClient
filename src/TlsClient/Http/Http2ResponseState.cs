using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TlsClient.Http.Hpack;

namespace TlsClient.Http
{
    /// <summary>
    /// 一次 HTTP/2 响应的累积状态：HPACK 解码器、头块缓冲、响应头、Set-Cookie 列表、响应体、状态码和结束标志。
    /// </summary>
    internal sealed class Http2ResponseState
    {
        private readonly HpackDecoder _decoder = new HpackDecoder();
        private readonly MemoryStream _headerBlock = new MemoryStream();

        public readonly Dictionary<string, string> Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public readonly List<string> SetCookieHeaders = new List<string>();
        public readonly MemoryStream Body = new MemoryStream();
        public int StatusCode;
        public bool EndStream;

        /// <summary>收到新的 HEADERS 帧时，用当前片段重置头块缓冲。</summary>
        public void StartHeaderBlock(byte[] payload, int offset, int length)
        {
            _headerBlock.SetLength(0);
            if (length > 0)
                _headerBlock.Write(payload, offset, length);
        }

        /// <summary>追加 CONTINUATION 帧里的头块片段。</summary>
        public void AppendHeaderBlock(byte[] payload)
        {
            _headerBlock.Write(payload, 0, payload.Length);
        }

        /// <summary>头块收集完整后执行 HPACK 解码，并合并到响应头。</summary>
        public void CompleteHeaderBlock()
        {
            foreach (var header in _decoder.Decode(_headerBlock.GetBuffer(), (int)_headerBlock.Length))
                ApplyHeader(header);
            _headerBlock.SetLength(0);
        }

        /// <summary>提取 :status，丢弃其他伪头；Set-Cookie 逐条保留，其余同名头用逗号拼接。</summary>
        private void ApplyHeader(KeyValuePair<string, string> header)
        {
            if (header.Key == ":status")
            {
                ApplyStatus(header.Value);
                return;
            }
            if (header.Key.StartsWith(":"))
                return;
            HttpHeaderUtility.Append(Headers, SetCookieHeaders, header.Key, header.Value);
        }

        /// <summary>校验并记录最终状态码；业务规则：忽略 1xx 信息响应，避免覆盖最终状态。</summary>
        /// <param name="value">:status 伪头文本。</param>
        internal void ApplyStatus(string value)
        {
            int status;
            if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out status)
                || status < 100 || status > 599)
                throw new IOException("HTTP/2 :status 无效: " + value);
            if (status >= 100 && status < 200)
                return;
            StatusCode = status;
        }
    }
}
