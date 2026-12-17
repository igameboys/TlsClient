using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using TlsClient.Http;
using TlsClient.Internal;

namespace TlsClient
{
    /// <summary>
    /// 纯 C# HTTPS GET 客户端（不依赖 curl.exe / native DLL / 代理程序）：
    /// 1. TLS 使用 BouncyCastle，支持 Curl（TLS 1.2）、Firefox 146、Chrome 120、Safari 16 指纹；
    /// 2. Firefox / Chrome / Safari 指纹下通过内置极简 HTTP/2 客户端发送请求（HPACK + Huffman）；
    /// 3. Curl 指纹下手写 HTTP/1.1 请求（Host 之后按传入顺序输出请求头）；
    /// 4. 支持代理：socks5h://、socks5://、http://、https://；
    /// 5. 响应体按 Content-Encoding 自动解压（gzip / deflate / br）。
    /// </summary>
    public static class TlsHttpClient
    {
        /// <summary>可选：默认代理地址；为 null 时直连。单次请求可用 proxy 参数覆盖。</summary>
        public static string DefaultProxy { get; set; }

        /// <summary>TCP 读写超时时间（毫秒），默认 20000。</summary>
        public static int TimeoutMilliseconds { get; set; } = 20000;

        /// <summary>
        /// 发送 GET 请求并返回完整响应（非 2xx 不抛异常，由调用方判断）。
        /// </summary>
        /// <param name="url">请求地址，只支持 https://。</param>
        /// <param name="headers">请求头列表，按顺序输出。</param>
        /// <param name="proxy">可选代理地址，覆盖 <see cref="DefaultProxy"/>。</param>
        /// <param name="profile">浏览器配置，默认 Curl（TLS 1.2 + HTTP/1.1）；Firefox 为 TLS 1.3 + HTTP/2。</param>
        public static HttpResponse GetResponse(
            string url,
            IReadOnlyList<KeyValuePair<string, string>> headers = null,
            string proxy = null,
            BrowserProfile profile = BrowserProfile.Curl)
        {
            return Send(url, headers, proxy ?? DefaultProxy, profile);
        }

        /// <summary>
        /// 异步发送 GET 请求并返回完整响应。
        /// 说明：BouncyCastle 的 TLS 握手与读写本身是同步阻塞的，这里通过线程池执行以避免阻塞调用线程。
        /// </summary>
        public static Task<HttpResponse> GetResponseAsync(
            string url,
            IReadOnlyList<KeyValuePair<string, string>> headers = null,
            string proxy = null,
            BrowserProfile profile = BrowserProfile.Curl)
        {
            return Task.Run(() => GetResponse(url, headers, proxy, profile));
        }

        /// <summary>
        /// 异步发送 GET 请求并返回响应文本；非 2xx 抛出 <see cref="System.Net.Http.HttpRequestException"/>。
        /// </summary>
        public static Task<string> GetStringAsync(
            string url,
            IReadOnlyList<KeyValuePair<string, string>> headers = null,
            string proxy = null,
            BrowserProfile profile = BrowserProfile.Curl)
        {
            return Task.Run(() => GetString(url, headers, proxy, profile));
        }

        /// <summary>
        /// 发送 GET 请求并返回响应文本；非 2xx 抛出 <see cref="System.Net.Http.HttpRequestException"/>。
        /// </summary>
        public static string GetString(
            string url,
            IReadOnlyList<KeyValuePair<string, string>> headers = null,
            string proxy = null,
            BrowserProfile profile = BrowserProfile.Curl)
        {
            HttpResponse response = GetResponse(url, headers, proxy, profile);
            if (!response.IsSuccessStatusCode)
                throw new System.Net.Http.HttpRequestException(
                    string.Format("HTTP {0} {1}: {2}", response.StatusCode, response.ReasonPhrase, Truncate(response.Body, 200)));
            return response.Body;
        }

        private static HttpResponse Send(
            string url,
            IReadOnlyList<KeyValuePair<string, string>> headers,
            string proxy,
            BrowserProfile profile)
        {
            var uri = new Uri(url);
            if (uri.Scheme != Uri.UriSchemeHttps)
                throw new NotSupportedException("只支持 https 地址");

            using (TlsConnection connection = TlsConnection.Open(uri, proxy, profile))
            {
                if (profile == BrowserProfile.Firefox || profile == BrowserProfile.Chrome || profile == BrowserProfile.Safari)
                    return Http2Client.Send(connection.Protocol, uri, headers, profile);
                byte[] requestBytes = BuildHttp11Request(uri, headers);
                connection.Protocol.WriteApplicationData(requestBytes, 0, requestBytes.Length);
                connection.Protocol.Flush();
                return HttpResponseReader.Read(connection.Protocol);
            }
        }

        /// <summary>
        /// 构造 HTTP/1.1 GET 请求文本：请求行 + Host + 调用方请求头（保持顺序）。
        /// </summary>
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
            return Encoding.ASCII.GetBytes(builder.ToString());
        }

        private static string HostHeader(Uri uri)
        {
            return uri.IsDefaultPort ? uri.Host : string.Format("{0}:{1}", uri.Host, uri.Port);
        }

        private static string Truncate(string text, int maxLength)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= maxLength)
                return text ?? "";
            return text.Substring(0, maxLength);
        }
    }
}
