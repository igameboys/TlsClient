using System;
using System.IO;
using System.Text;

namespace TlsClient.Proxy
{
    /// <summary>
    /// HTTP 代理客户端（纯 C# 实现）：
    /// http://user:pass@host:port  —— 明文连接代理，用 CONNECT 打通到目标主机的隧道；
    /// https://user:pass@host:port —— 先与代理做 TLS，再在加密流中发送 CONNECT；
    /// 支持 Basic 代理认证（Proxy-Authorization）。
    /// </summary>
    internal sealed class HttpProxy
    {
        private const int DefaultHttpPort = 80;
        private const int DefaultHttpsPort = 443;

        public string Host { get; }
        public int Port { get; }
        public string UserName { get; }
        public string Password { get; }
        public bool UseTls { get; }

        private HttpProxy(string host, int port, string userName, string password, bool useTls)
        {
            Host = host;
            Port = port;
            UserName = userName;
            Password = password;
            UseTls = useTls;
        }

        /// <summary>解析代理地址（支持 http:// 与 https://，可选 user:pass 用户信息）。</summary>
        public static HttpProxy Parse(string proxy)
        {
            var uri = new Uri(proxy);
            bool useTls = uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase);
            if (!useTls && !uri.Scheme.Equals("http", StringComparison.OrdinalIgnoreCase))
                throw new NotSupportedException("只支持 http:// 或 https:// 代理");
            if (string.IsNullOrEmpty(uri.Host))
                throw new ArgumentException("代理地址缺少主机名");

            ProxyUserInfo.Parse(uri.UserInfo, out string userName, out string password);
            int port = uri.Port > 0 ? uri.Port : (useTls ? DefaultHttpsPort : DefaultHttpPort);
            return new HttpProxy(uri.Host, port, userName, password, useTls);
        }

        /// <summary>在已连上代理的流上发送 CONNECT 请求，返回供后续 TLS 握手使用的隧道流。</summary>
        /// <param name="stream">与代理相连的底层流。</param>
        /// <param name="targetHost">目标主机。</param>
        /// <param name="targetPort">目标端口。</param>
        /// <returns>可能包含 CONNECT 响应后提前到达字节的隧道流。</returns>
        public Stream Tunnel(Stream stream, string targetHost, int targetPort)
        {
            string request = BuildConnectRequest(targetHost, targetPort);
            byte[] requestBytes = Encoding.ASCII.GetBytes(request);
            stream.Write(requestBytes, 0, requestBytes.Length);
            stream.Flush();
            return ReadAndValidateResponse(stream);
        }

        private string BuildConnectRequest(string targetHost, int targetPort)
        {
            string target = string.Format("{0}:{1}", targetHost, targetPort);
            var builder = new StringBuilder();
            builder.Append("CONNECT ").Append(target).Append(" HTTP/1.1\r\n");
            builder.Append("Host: ").Append(target).Append("\r\n");
            if (!string.IsNullOrEmpty(UserName))
            {
                string token = Convert.ToBase64String(Encoding.UTF8.GetBytes(UserName + ":" + Password));
                builder.Append("Proxy-Authorization: Basic ").Append(token).Append("\r\n");
            }
            builder.Append("\r\n");
            return builder.ToString();
        }

        /// <summary>校验 CONNECT 响应状态，并把响应头之后的多余字节包装回隧道流。</summary>
        internal static Stream ReadAndValidateResponse(Stream stream)
        {
            byte[] leftover;
            string headerText = ReadResponseHeader(stream, out leftover);
            string statusLine = headerText.Split(new[] { "\r\n" }, StringSplitOptions.None)[0];
            string[] parts = statusLine.Split(new[] { ' ' }, 3);
            int statusCode;
            if (parts.Length < 2 || !int.TryParse(parts[1], out statusCode))
                throw new IOException("HTTP 代理返回无效响应: " + statusLine);
            if (statusCode < 200 || statusCode >= 300)
                throw new IOException("HTTP 代理 CONNECT 失败: " + statusLine);
            return leftover.Length > 0 ? (Stream)new BufferedPrefixStream(leftover, stream) : stream;
        }

        /// <summary>逐块读取直到出现头结束标记 \r\n\r\n，并保留头之后的多余字节。</summary>
        /// <param name="stream">与代理相连的流。</param>
        /// <param name="leftover">输出参数：头结束标记之后已读入的字节。</param>
        private static string ReadResponseHeader(Stream stream, out byte[] leftover)
        {
            var header = new MemoryStream(256);
            byte[] buffer = new byte[4096];
            int filled = 0;
            while (true)
            {
                int read = stream.Read(buffer, filled, buffer.Length - filled);
                if (read <= 0)
                    throw new IOException("HTTP 代理连接已关闭");
                filled += read;
                int end = FindHeaderEnd(buffer, filled);
                if (end >= 0)
                {
                    header.Write(buffer, 0, end + 4);
                    leftover = CopyTail(buffer, end + 4, filled - (end + 4));
                    return Encoding.ASCII.GetString(header.GetBuffer(), 0, (int)header.Length);
                }
                // 保留最后 3 字节，防止 \r\n\r\n 跨越两次读取被漏判
                int keep = Math.Min(3, filled);
                header.Write(buffer, 0, filled - keep);
                if (keep > 0)
                    Buffer.BlockCopy(buffer, filled - keep, buffer, 0, keep);
                filled = keep;
            }
        }

        /// <summary>复制头结束标记之后的剩余字节，避免后续读取丢失已到达的数据。</summary>
        private static byte[] CopyTail(byte[] buffer, int offset, int count)
        {
            if (count <= 0)
                return Array.Empty<byte>();
            byte[] tail = new byte[count];
            Buffer.BlockCopy(buffer, offset, tail, 0, count);
            return tail;
        }

        private static int FindHeaderEnd(byte[] buffer, int length)
        {
            for (int i = 0; i + 3 < length; i++)
            {
                if (buffer[i] == (byte)'\r' && buffer[i + 1] == (byte)'\n'
                    && buffer[i + 2] == (byte)'\r' && buffer[i + 3] == (byte)'\n')
                    return i;
            }
            return -1;
        }
    }
}
