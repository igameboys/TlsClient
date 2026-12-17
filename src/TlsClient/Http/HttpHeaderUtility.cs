using System.Collections.Generic;

namespace TlsClient.Http
{
    /// <summary>
    /// HTTP 响应头合并工具：HTTP/1.1 与 HTTP/2 共用，同名响应头用逗号拼接保留。
    /// </summary>
    internal static class HttpHeaderUtility
    {
        /// <summary>向头字典追加或合并一个响应头。</summary>
        public static void Append(Dictionary<string, string> headers, string name, string value)
        {
            string oldValue;
            headers[name] = headers.TryGetValue(name, out oldValue)
                ? oldValue + ", " + value
                : value;
        }
    }
}
