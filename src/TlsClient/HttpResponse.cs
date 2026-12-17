using System.Collections.Generic;

namespace TlsClient
{
    /// <summary>
    /// HTTP 响应结果（非 2xx 不会抛异常，由调用方通过 <see cref="StatusCode"/> 判断）。
    /// </summary>
    public sealed class HttpResponse
    {
        public HttpResponse(
            int statusCode,
            string reasonPhrase,
            IReadOnlyDictionary<string, string> headers,
            string body,
            string cookie = null)
        {
            StatusCode = statusCode;
            ReasonPhrase = reasonPhrase ?? "";
            Headers = headers ?? new Dictionary<string, string>();
            Body = body ?? "";
            Cookie = cookie ?? "";
        }

        /// <summary>HTTP 状态码。</summary>
        public int StatusCode { get; }

        /// <summary>状态短语（HTTP/2 无短语时由客户端按状态码补全）。</summary>
        public string ReasonPhrase { get; }

        /// <summary>响应头字典（键不区分大小写；同名响应头用 ", " 拼接）。</summary>
        public IReadOnlyDictionary<string, string> Headers { get; }

        /// <summary>已按 Content-Encoding 解压后的响应体文本（UTF-8）。</summary>
        public string Body { get; }

        /// <summary>
        /// 高层浏览器客户端自动合并后的 Cookie（传入 Cookie + 各次响应 Set-Cookie）；
        /// 底层 <see cref="TlsHttpClient"/> 不解析 Cookie，该值为空字符串。
        /// </summary>
        public string Cookie { get; }

        /// <summary>状态码是否在 200-299 范围内。</summary>
        public bool IsSuccessStatusCode => StatusCode >= 200 && StatusCode < 300;

        /// <summary>
        /// 按名称尝试获取响应头值（忽略大小写由字典的比较器保证）。
        /// </summary>
        public bool TryGetHeader(string name, out string value)
        {
            if (Headers == null)
            {
                value = null;
                return false;
            }
            return Headers.TryGetValue(name, out value);
        }
    }
}
