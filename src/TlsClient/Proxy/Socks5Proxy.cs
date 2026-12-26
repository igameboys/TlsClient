using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using TlsClient.Internal;

namespace TlsClient.Proxy
{
    /// <summary>
    /// SOCKS5 代理客户端（纯 C# 实现）：
    /// socks5h://user:pass@host:port —— 域名交给代理解析（远程 DNS）；
    /// socks5://user:pass@host:port  —— 本地解析域名后把 IP 交给代理；
    /// 支持无认证（0x00）与用户名密码认证（0x02，RFC 1929）。
    /// </summary>
    internal sealed class Socks5Proxy
    {
        private const byte Version = 0x05;
        private const byte AuthVersion = 0x01;
        private const byte MethodNoAuth = 0x00;
        private const byte MethodUserPass = 0x02;
        private const byte MethodNoAcceptable = 0xFF;
        private const byte CommandConnect = 0x01;
        private const byte AddressIPv4 = 0x01;
        private const byte AddressDomain = 0x03;
        private const byte AddressIPv6 = 0x04;
        private const int DefaultPort = 1080;

        public string Host { get; }
        public int Port { get; }
        public string UserName { get; }
        public string Password { get; }
        public bool RemoteDns { get; }

        private Socks5Proxy(string host, int port, string userName, string password, bool remoteDns)
        {
            Host = host;
            Port = port;
            UserName = userName;
            Password = password;
            RemoteDns = remoteDns;
        }

        /// <summary>解析 socks5:// 或 socks5h:// 代理地址。</summary>
        public static Socks5Proxy Parse(string proxy)
        {
            var uri = new Uri(proxy);
            bool remoteDns = uri.Scheme.Equals("socks5h", StringComparison.OrdinalIgnoreCase);
            if (!remoteDns && !uri.Scheme.Equals("socks5", StringComparison.OrdinalIgnoreCase))
                throw new NotSupportedException("只支持 socks5h:// 或 socks5:// 代理");
            if (string.IsNullOrEmpty(uri.Host))
                throw new ArgumentException("代理地址缺少主机名");

            ProxyUserInfo.Parse(uri.UserInfo, out string userName, out string password);
            int port = uri.Port > 0 ? uri.Port : DefaultPort;
            return new Socks5Proxy(uri.Host, port, userName, password, remoteDns);
        }

        /// <summary>完成 SOCKS5 握手并请求代理连接目标主机。</summary>
        /// <param name="stream">与代理相连的流。</param>
        /// <param name="targetHost">目标主机（已为 punycode 形式）。</param>
        /// <param name="targetPort">目标端口。</param>
        /// <param name="timeoutMilliseconds">本地 DNS 解析超时（毫秒）。</param>
        public void Tunnel(NetworkStream stream, string targetHost, int targetPort, int timeoutMilliseconds = 0)
        {
            NegotiateAuth(stream);
            SendConnectRequest(stream, targetHost, targetPort, timeoutMilliseconds);
            ReadConnectReply(stream);
        }

        // ---------- 认证 ----------

        /// <summary>协商认证方式：有凭据时仅通告用户名密码认证，防止代理静默降级。</summary>
        /// <param name="stream">与 SOCKS5 代理相连的流。</param>
        internal void NegotiateAuth(Stream stream)
        {
            bool hasCredentials = !string.IsNullOrEmpty(UserName);
            // 业务规则：显式提供凭据时只通告用户名密码认证，避免代理降级为无认证而静默忽略凭据
            byte[] greeting = hasCredentials
                ? new byte[] { Version, 1, MethodUserPass }
                : new byte[] { Version, 1, MethodNoAuth };
            stream.Write(greeting, 0, greeting.Length);

            byte[] reply = ReadExact(stream, 2);
            if (reply[0] != Version)
                throw new IOException("SOCKS5 代理响应版本错误");
            if (reply[1] == MethodNoAcceptable)
                throw new IOException("SOCKS5 代理不接受任何认证方式");
            if (reply[1] == MethodNoAuth)
                return;
            if (reply[1] == MethodUserPass)
            {
                if (!hasCredentials)
                    throw new IOException("SOCKS5 代理要求用户名密码认证");
                SendUserPass(stream);
                return;
            }
            throw new IOException("SOCKS5 代理返回不支持的认证方式: " + reply[1]);
        }

        private void SendUserPass(Stream stream)
        {
            byte[] userBytes = Encoding.UTF8.GetBytes(UserName);
            byte[] passwordBytes = Encoding.UTF8.GetBytes(Password ?? "");
            if (userBytes.Length > 255 || passwordBytes.Length > 255)
                throw new ArgumentException("SOCKS5 用户名或密码长度不能超过 255 字节");

            byte[] request = new byte[3 + userBytes.Length + passwordBytes.Length];
            request[0] = AuthVersion;
            request[1] = (byte)userBytes.Length;
            userBytes.CopyTo(request, 2);
            request[2 + userBytes.Length] = (byte)passwordBytes.Length;
            passwordBytes.CopyTo(request, 3 + userBytes.Length);
            stream.Write(request, 0, request.Length);

            byte[] reply = ReadExact(stream, 2);
            if (reply[0] != AuthVersion || reply[1] != 0x00)
                throw new IOException("SOCKS5 用户名密码认证失败");
        }

        // ---------- 连接目标 ----------

        private void SendConnectRequest(NetworkStream stream, string targetHost, int targetPort, int timeoutMilliseconds)
        {
            byte addressType;
            byte[] address = BuildTargetAddress(targetHost, timeoutMilliseconds, out addressType);
            byte[] request = new byte[4 + address.Length + 2];
            request[0] = Version;
            request[1] = CommandConnect;
            request[2] = 0x00;
            request[3] = addressType;
            address.CopyTo(request, 4);
            request[request.Length - 2] = (byte)(targetPort >> 8);
            request[request.Length - 1] = (byte)(targetPort & 0xFF);
            stream.Write(request, 0, request.Length);
        }

        private byte[] BuildTargetAddress(string targetHost, int timeoutMilliseconds, out byte addressType)
        {
            if (!RemoteDns)
            {
                IPAddress ip = DnsResolver.Resolve(targetHost, timeoutMilliseconds);
                addressType = ip.AddressFamily == AddressFamily.InterNetworkV6 ? AddressIPv6 : AddressIPv4;
                return ip.GetAddressBytes();
            }
            byte[] hostBytes = Encoding.ASCII.GetBytes(targetHost);
            if (hostBytes.Length > 255)
                throw new ArgumentException("目标域名长度不能超过 255 字节");
            addressType = AddressDomain;
            byte[] address = new byte[1 + hostBytes.Length];
            address[0] = (byte)hostBytes.Length;
            hostBytes.CopyTo(address, 1);
            return address;
        }

        private static void ReadConnectReply(NetworkStream stream)
        {
            byte[] replyHeader = ReadExact(stream, 4);
            if (replyHeader[0] != Version)
                throw new IOException("SOCKS5 代理响应版本错误");
            if (replyHeader[1] != 0x00)
                throw new IOException("SOCKS5 代理连接目标失败: " + GetReplyMessage(replyHeader[1]));

            int skipLength;
            if (replyHeader[3] == AddressIPv4)
                skipLength = 4 + 2;
            else if (replyHeader[3] == AddressIPv6)
                skipLength = 16 + 2;
            else if (replyHeader[3] == AddressDomain)
                skipLength = ReadExact(stream, 1)[0] + 2;
            else
                throw new IOException("SOCKS5 代理返回未知地址类型: " + replyHeader[3]);
            ReadExact(stream, skipLength); // 丢弃 BND.ADDR + BND.PORT
        }

        private static byte[] ReadExact(Stream stream, int count)
        {
            byte[] buffer = new byte[count];
            int offset = 0;
            while (offset < count)
            {
                int read = stream.Read(buffer, offset, count - offset);
                if (read <= 0)
                    throw new IOException("SOCKS5 代理连接已关闭");
                offset += read;
            }
            return buffer;
        }

        private static string GetReplyMessage(byte replyCode)
        {
            switch (replyCode)
            {
                case 0x01: return "general failure";
                case 0x02: return "connection not allowed";
                case 0x03: return "network unreachable";
                case 0x04: return "host unreachable";
                case 0x05: return "connection refused";
                case 0x06: return "TTL expired";
                case 0x07: return "command not supported";
                case 0x08: return "address type not supported";
                default: return "error " + replyCode;
            }
        }
    }
}
