using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using TlsClient.Http;

namespace TlsClient.Internal
{
    /// <summary>底层 GET 请求公共发送逻辑，供静态门面与实例会话共用。</summary>
    internal static class TlsHttpSender
    {
        /// <summary>发送 GET 请求并返回完整响应；仅支持 https。</summary>
        /// <param name="url">请求地址。</param>
        /// <param name="headers">按顺序输出的服务端无关请求头。</param>
        /// <param name="options">连接层参数。</param>
        /// <param name="profile">TLS/HTTP 指纹配置。</param>
        /// <param name="cancellationToken">取消令牌，可中断阻塞握手与读写。</param>
        public static HttpResponse Send(
            string url,
            IReadOnlyList<KeyValuePair<string, string>> headers,
            ConnectionOptions options,
            BrowserProfile profile,
            CancellationToken cancellationToken)
        {
            var uri = new Uri(url);
            if (uri.Scheme != Uri.UriSchemeHttps)
                throw new NotSupportedException("只支持 https 地址");

            // 业务规则：单次读/写超时无法限制服务端持续发送合法帧的总耗时，
            // 因此用链接令牌为整个建连、握手与响应读取设置统一上限。
            using (CancellationTokenSource timeoutSource = CreateTimeoutSource(options.TimeoutMilliseconds, cancellationToken))
            {
                CancellationToken effectiveToken = timeoutSource.Token;
                try
                {
                    using (TlsConnection connection = TlsConnection.Open(uri, options, profile, effectiveToken))
                    {
                        effectiveToken.ThrowIfCancellationRequested();
                        if (profile == BrowserProfile.Firefox || profile == BrowserProfile.Chrome || profile == BrowserProfile.Safari)
                            return Http2Client.Send(connection.Protocol, uri, headers, profile);
                        SendHttp11(connection, uri, headers);
                        return HttpResponseReader.Read(connection.Protocol);
                    }
                }
                catch (Exception ex) when (effectiveToken.IsCancellationRequested)
                {
                    if (cancellationToken.IsCancellationRequested)
                        throw new OperationCanceledException(cancellationToken);
                    throw new IOException("请求超时: " + uri.Host, ex);
                }
            }
        }

        /// <summary>创建链接调用方取消与整体超时的令牌源；timeoutMilliseconds 为 0 时不启用超时。</summary>
        internal static CancellationTokenSource CreateTimeoutSource(int timeoutMilliseconds, CancellationToken cancellationToken)
        {
            var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            if (timeoutMilliseconds > 0)
                source.CancelAfter(timeoutMilliseconds);
            return source;
        }

        /// <summary>发送 GET 请求并返回响应文本；非 2xx 抛出 HttpRequestException。</summary>
        public static string GetString(
            string url,
            IReadOnlyList<KeyValuePair<string, string>> headers,
            ConnectionOptions options,
            BrowserProfile profile,
            CancellationToken cancellationToken)
        {
            HttpResponse response = Send(url, headers, options, profile, cancellationToken);
            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException(string.Format(
                    "HTTP {0} {1}: {2}", response.StatusCode, response.ReasonPhrase, Truncate(response.Body, 200)));
            return response.Body;
        }

        /// <summary>按 HTTP/1.1 写出请求并 flush。</summary>
        private static void SendHttp11(TlsConnection connection, Uri uri, IReadOnlyList<KeyValuePair<string, string>> headers)
        {
            byte[] requestBytes = BuildHttp11Request(uri, headers);
            connection.Protocol.WriteApplicationData(requestBytes, 0, requestBytes.Length);
            connection.Protocol.Flush();
        }

        /// <summary>构造 HTTP/1.1 GET 请求文本：请求行 + Host + 调用方请求头（保持顺序）。</summary>
        private static byte[] BuildHttp11Request(Uri uri, IReadOnlyList<KeyValuePair<string, string>> headers)
        {
            var builder = new StringBuilder();
            builder.Append("GET ").Append(uri.PathAndQuery).Append(" HTTP/1.1\r\n");
            builder.Append("Host: ").Append(HostHeader(uri)).Append("\r\n");
            if (headers != null)
            {
                foreach (KeyValuePair<string, string> header in headers)
                    builder.Append(header.Key).Append(": ").Append(header.Value).Append("\r\n");
            }
            builder.Append("\r\n");
            return Encoding.UTF8.GetBytes(builder.ToString());
        }

        private static string HostHeader(Uri uri)
        {
            string host = TlsHelloBuilder.ToAsciiHost(uri.Host);
            return uri.IsDefaultPort ? host : string.Format("{0}:{1}", host, uri.Port);
        }

        private static string Truncate(string text, int maxLength)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= maxLength)
                return text ?? "";
            return text.Substring(0, maxLength);
        }
    }
}
