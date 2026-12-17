using Org.BouncyCastle.Tls;
using Org.BouncyCastle.Tls.Crypto.Impl.BC;
using Org.BouncyCastle.Security;
using System;
using System.IO;
using System.Net.Sockets;
using TlsClient.Proxy;
using TlsClient.Tls;

namespace TlsClient.Internal
{
    /// <summary>
    /// 一条 TCP（可经代理）+ BouncyCastle TLS 连接，用完即弃；并发时每个请求各开一条。
    /// </summary>
    internal sealed class TlsConnection : IDisposable
    {
        private readonly TcpClient _tcpClient;
        private readonly NetworkStream _networkStream;

        /// <summary>握手完成后的 TLS 协议实例，用于读写应用数据。</summary>
        public TlsClientProtocol Protocol { get; private set; }

        private TlsConnection(TcpClient tcpClient, NetworkStream networkStream, TlsClientProtocol protocol)
        {
            _tcpClient = tcpClient;
            _networkStream = networkStream;
            Protocol = protocol;
        }

        /// <summary>
        /// 建立到目标主机的 TLS 连接；proxy 为空时直连，否则通过指定代理建立隧道。
        /// </summary>
        public static TlsConnection Open(Uri uri, string proxy, BrowserProfile profile)
        {
            var tcpClient = new TcpClient();
            try
            {
                string proxyAddress = string.IsNullOrWhiteSpace(proxy) ? null : proxy.Trim();
                int port = uri.IsDefaultPort ? 443 : uri.Port;
                TlsClientProtocol protocol = proxyAddress == null
                    ? OpenDirect(tcpClient, uri.Host, port, profile)
                    : OpenViaProxy(tcpClient, uri.Host, port, proxyAddress, profile);
                return new TlsConnection(tcpClient, tcpClient.GetStream(), protocol);
            }
            catch
            {
                tcpClient.Dispose();
                throw;
            }
        }

        private static TlsClientProtocol OpenDirect(TcpClient tcpClient, string host, int port, BrowserProfile profile)
        {
            tcpClient.Connect(host, port);
            NetworkStream networkStream = tcpClient.GetStream();
            ApplyTimeout(networkStream);
            return Handshake(networkStream, host, profile);
        }

        private static TlsClientProtocol OpenViaProxy(TcpClient tcpClient, string host, int port, string proxy, BrowserProfile profile)
        {
            string scheme = GetProxyScheme(proxy);
            if (scheme == "socks5" || scheme == "socks5h")
                return OpenViaSocks5Proxy(tcpClient, host, port, proxy, profile);
            if (scheme == "http" || scheme == "https")
                return OpenViaHttpProxy(tcpClient, host, port, proxy, profile);
            throw new NotSupportedException("不支持的代理协议: " + scheme);
        }

        private static TlsClientProtocol OpenViaSocks5Proxy(TcpClient tcpClient, string host, int port, string proxyAddress, BrowserProfile profile)
        {
            Socks5Proxy socksProxy = Socks5Proxy.Parse(proxyAddress);
            tcpClient.Connect(socksProxy.Host, socksProxy.Port);
            NetworkStream networkStream = tcpClient.GetStream();
            ApplyTimeout(networkStream);
            socksProxy.Tunnel(networkStream, host, port);
            return Handshake(networkStream, host, profile);
        }

        private static TlsClientProtocol OpenViaHttpProxy(TcpClient tcpClient, string host, int port, string proxyAddress, BrowserProfile profile)
        {
            HttpProxy httpProxy = HttpProxy.Parse(proxyAddress);
            tcpClient.Connect(httpProxy.Host, httpProxy.Port);
            NetworkStream networkStream = tcpClient.GetStream();
            ApplyTimeout(networkStream);
            Stream tunnelStream = networkStream;
            if (httpProxy.UseTls)
            {
                // https 代理：先与代理完成 TLS，后续 CONNECT 和目标 TLS 都在该加密流中传输
                TlsClientProtocol proxyProtocol = Handshake(networkStream, httpProxy.Host, profile);
                tunnelStream = proxyProtocol.Stream;
            }
            httpProxy.Tunnel(tunnelStream, host, port);
            return Handshake(tunnelStream, host, profile);
        }

        private static string GetProxyScheme(string proxy)
        {
            int index = proxy.IndexOf("://", StringComparison.Ordinal);
            if (index <= 0)
                throw new ArgumentException("代理地址格式错误: " + proxy);
            return proxy.Substring(0, index).ToLowerInvariant();
        }

        private static void ApplyTimeout(NetworkStream networkStream)
        {
            int timeout = TlsHttpClient.TimeoutMilliseconds;
            networkStream.ReadTimeout = timeout;
            networkStream.WriteTimeout = timeout;
        }

        private static TlsClientProtocol Handshake(Stream stream, string serverName, BrowserProfile profile)
        {
            var protocol = new TlsClientProtocol(stream);
            var crypto = new BcTlsCrypto(new SecureRandom());
            Org.BouncyCastle.Tls.TlsClient tlsClient = CreateTlsClient(profile, crypto, serverName);
            protocol.Connect(tlsClient);
            return protocol;
        }

        /// <summary>根据浏览器配置创建对应的 TLS ClientHello 实现；未实现的配置抛出异常。</summary>
        private static Org.BouncyCastle.Tls.TlsClient CreateTlsClient(BrowserProfile profile, BcTlsCrypto crypto, string serverName)
        {
            switch (profile)
            {
                case BrowserProfile.Curl:
                    return new CurlTlsHello(crypto, serverName);
                case BrowserProfile.Firefox:
                    return new FirefoxTlsHello(crypto, serverName);
                case BrowserProfile.Chrome:
                    return new ChromeTlsHello(crypto, serverName);
                case BrowserProfile.Safari:
                    return new SafariTlsHello(crypto, serverName);
                default:
                    throw new NotSupportedException("暂未实现 " + profile + " 的 TLS 指纹");
            }
        }

        /// <summary>关闭底层网络流与 TCP 连接。</summary>
        public void Dispose()
        {
            _networkStream?.Dispose();
            _tcpClient?.Dispose();
        }
    }
}
