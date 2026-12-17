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

        /// <summary>在已连上代理的流上发送 CONNECT 请求，建立到目标主机的隧道。</summary>
        public void Tunnel(Stream stream, string targetHost, int targetPort)
        {
            string request = BuildConnectRequest(targetHost, targetPort);
            byte[] requestBytes = Encoding.ASCII.GetBytes(request);
            stream.Write(requestBytes, 0, requestBytes.Length);
            stream.Flush();
            ReadAndValidateResponse(stream);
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

        private static void ReadAndValidateResponse(Stream stream)
        {
            string headerText = ReadResponseHeader(stream);
            string statusLine = headerText.Split(new[] { "\r\n" }, StringSplitOptions.None)[0];
            string[] parts = statusLine.Split(new[] { ' ' }, 3);
            int statusCode;
            if (parts.Length < 2 || !int.TryParse(parts[1], out statusCode))
                throw new IOException("HTTP 代理返回无效响应: " + statusLine);
            if (statusCode < 200 || statusCode >= 300)
                throw new IOException("HTTP 代理 CONNECT 失败: " + statusLine);
        }

        private static string ReadResponseHeader(Stream stream)
        {
            var headerBuilder = new StringBuilder();
            while (true)
            {
                int currentByte = stream.ReadByte();
                if (currentByte < 0)
                    throw new IOException("HTTP 代理连接已关闭");
                headerBuilder.Append((char)currentByte);
                if (EndsWithHeaderTerminator(headerBuilder))
                    return headerBuilder.ToString();
            }
        }

        private static bool EndsWithHeaderTerminator(StringBuilder headerBuilder)
        {
            int length = headerBuilder.Length;
            return length >= 4
                && headerBuilder[length - 4] == '\r' && headerBuilder[length - 3] == '\n'
                && headerBuilder[length - 2] == '\r' && headerBuilder[length - 1] == '\n';
        }
    }
}
