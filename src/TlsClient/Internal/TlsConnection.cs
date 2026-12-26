using BouncyCastleOrdered.Tls;
using BouncyCastleOrdered.Tls.Crypto.Impl.BC;
using BouncyCastleOrdered.Security;
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using TlsClient.Proxy;
using TlsClient.Tls;

namespace TlsClient.Internal
{
    /// <summary>
    /// 一条 TCP（可经代理）+ BouncyCastle TLS 连接，用完即弃；并发时每个请求各开一条。
    /// </summary>
    internal sealed class TlsConnection : IDisposable
    {
        // BouncyCastle SecureRandom 本身线程安全，共享单例可避免 Task.Run 高并发下按线程重复初始化
        private static readonly SecureRandom SharedSecureRandom = new SecureRandom();
        // BcTlsCrypto 仅持有 SharedSecureRandom、无其他可变状态，可共享以避免每次握手重复分配
        private static readonly BcTlsCrypto SharedCrypto = new BcTlsCrypto(SharedSecureRandom);

        private readonly TcpClient _tcpClient;
        private readonly NetworkStream _networkStream;
        private readonly TlsClientProtocol _proxyProtocol;
        private readonly CancellationTokenRegistration _cancellationRegistration;

        /// <summary>握手完成后的 TLS 协议实例，用于读写应用数据。</summary>
        public TlsClientProtocol Protocol { get; private set; }

        private TlsConnection(
            TcpClient tcpClient,
            NetworkStream networkStream,
            TlsClientProtocol protocol,
            TlsClientProtocol proxyProtocol,
            CancellationTokenRegistration cancellationRegistration)
        {
            _tcpClient = tcpClient;
            _networkStream = networkStream;
            Protocol = protocol;
            _proxyProtocol = proxyProtocol;
            _cancellationRegistration = cancellationRegistration;
        }

        /// <summary>建立到目标主机的 TLS 连接，并支持通过取消令牌中断阻塞的握手与读写。</summary>
        /// <param name="uri">目标 https 地址。</param>
        /// <param name="options">连接参数：代理、超时与证书校验开关。</param>
        /// <param name="profile">目标站点的 TLS/HTTP 指纹。</param>
        /// <param name="cancellationToken">取消令牌。</param>
        public static TlsConnection Open(Uri uri, ConnectionOptions options, BrowserProfile profile, CancellationToken cancellationToken)
        {
            var tcpClient = new TcpClient();
            CancellationTokenRegistration registration = default(CancellationTokenRegistration);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (cancellationToken.CanBeCanceled)
                    registration = cancellationToken.Register(() => tcpClient.Dispose());

                string host = TlsHelloBuilder.ToAsciiHost(uri.Host);
                int port = uri.IsDefaultPort ? 443 : uri.Port;
                TlsClientProtocol proxyProtocol;
                TlsClientProtocol protocol = options.Proxy == null
                    ? OpenDirect(tcpClient, host, port, options, profile, out proxyProtocol)
                    : OpenViaProxy(tcpClient, host, port, options, profile, out proxyProtocol);
                return new TlsConnection(tcpClient, tcpClient.GetStream(), protocol, proxyProtocol, registration);
            }
            catch
            {
                registration.Dispose();
                tcpClient.Dispose();
                throw;
            }
        }

        private static TlsClientProtocol OpenDirect(
            TcpClient tcpClient, string host, int port, ConnectionOptions options, BrowserProfile profile, out TlsClientProtocol proxyProtocol)
        {
            proxyProtocol = null;
            ConnectWithTimeout(tcpClient, host, port, options);
            NetworkStream networkStream = tcpClient.GetStream();
            ApplyTimeout(networkStream, options);
            return Handshake(networkStream, host, options, profile);
        }

        private static TlsClientProtocol OpenViaProxy(
            TcpClient tcpClient, string host, int port, ConnectionOptions options, BrowserProfile profile, out TlsClientProtocol proxyProtocol)
        {
            proxyProtocol = null;
            string proxy = options.Proxy;
            string scheme = GetProxyScheme(proxy);
            if (scheme == "socks5" || scheme == "socks5h")
                return OpenViaSocks5Proxy(tcpClient, host, port, proxy, options, profile);
            if (scheme == "http" || scheme == "https")
                return OpenViaHttpProxy(tcpClient, host, port, proxy, options, profile, out proxyProtocol);
            throw new NotSupportedException("不支持的代理协议: " + scheme);
        }

        private static TlsClientProtocol OpenViaSocks5Proxy(
            TcpClient tcpClient, string host, int port, string proxyAddress, ConnectionOptions options, BrowserProfile profile)
        {
            Socks5Proxy socksProxy = Socks5Proxy.Parse(proxyAddress);
            ConnectWithTimeout(tcpClient, socksProxy.Host, socksProxy.Port, options);
            NetworkStream networkStream = tcpClient.GetStream();
            ApplyTimeout(networkStream, options);
            socksProxy.Tunnel(networkStream, host, port, options.TimeoutMilliseconds);
            return Handshake(networkStream, host, options, profile);
        }

        private static TlsClientProtocol OpenViaHttpProxy(
            TcpClient tcpClient, string host, int port, string proxyAddress, ConnectionOptions options, BrowserProfile profile, out TlsClientProtocol proxyProtocol)
        {
            proxyProtocol = null;
            HttpProxy httpProxy = HttpProxy.Parse(proxyAddress);
            ConnectWithTimeout(tcpClient, httpProxy.Host, httpProxy.Port, options);
            NetworkStream networkStream = tcpClient.GetStream();
            ApplyTimeout(networkStream, options);
            Stream tunnelStream = networkStream;
            if (httpProxy.UseTls)
            {
                // https 代理：使用通用 TLS 参数握手代理，再在加密流中发送 CONNECT 与目标 TLS
                proxyProtocol = HandshakeProxy(networkStream, httpProxy.Host, options);
                tunnelStream = proxyProtocol.Stream;
            }
            tunnelStream = httpProxy.Tunnel(tunnelStream, host, port);
            return Handshake(tunnelStream, host, options, profile);
        }

        /// <summary>先受控解析域名，再按连接超时发起 TCP 连接。</summary>
        private static void ConnectWithTimeout(TcpClient tcpClient, string host, int port, ConnectionOptions options)
        {
            IPAddress address = DnsResolver.Resolve(host, options.TimeoutMilliseconds);
            ConnectToAddress(tcpClient, address, port, options.TimeoutMilliseconds);
        }

        /// <summary>连接到已解析的 IP；timeout 为 0 时不使用单次等待超时。</summary>
        private static void ConnectToAddress(TcpClient tcpClient, IPAddress address, int port, int timeout)
        {
            if (timeout <= 0)
            {
                tcpClient.Connect(address, port);
                return;
            }
            Task connectTask = tcpClient.ConnectAsync(address, port);
            try
            {
                if (!connectTask.Wait(timeout))
                    throw new IOException("连接超时: " + address + ":" + port);
            }
            catch (AggregateException ex)
            {
                throw ex.InnerException ?? ex;
            }
        }

        private static string GetProxyScheme(string proxy)
        {
            int index = proxy.IndexOf("://", StringComparison.Ordinal);
            if (index <= 0)
                throw new ArgumentException("代理地址格式错误: " + proxy);
            return proxy.Substring(0, index).ToLowerInvariant();
        }

        private static void ApplyTimeout(NetworkStream networkStream, ConnectionOptions options)
        {
            networkStream.ReadTimeout = options.TimeoutMilliseconds;
            networkStream.WriteTimeout = options.TimeoutMilliseconds;
        }

        /// <summary>与目标主机完成 TLS 握手，使用所选浏览器指纹。</summary>
        private static TlsClientProtocol Handshake(Stream stream, string serverName, ConnectionOptions options, BrowserProfile profile)
        {
            var protocol = new TlsClientProtocol(stream);
            BouncyCastleOrdered.Tls.TlsClient tlsClient = CreateTlsClient(profile, SharedCrypto, serverName, options.ValidateServerCertificate);
            protocol.Connect(tlsClient);
            return protocol;
        }

        /// <summary>与 HTTPS 代理完成 TLS 握手，使用通用 TLS 1.2 参数而非目标浏览器指纹。</summary>
        private static TlsClientProtocol HandshakeProxy(Stream stream, string proxyHost, ConnectionOptions options)
        {
            var protocol = new TlsClientProtocol(stream);
            protocol.Connect(new ProxyTlsHello(SharedCrypto, proxyHost, options.ValidateServerCertificate));
            return protocol;
        }

        /// <summary>根据浏览器配置创建对应的 TLS ClientHello 实现；未实现的配置抛出异常。</summary>
        private static BouncyCastleOrdered.Tls.TlsClient CreateTlsClient(
            BrowserProfile profile, BcTlsCrypto crypto, string serverName, bool validateCertificate)
        {
            switch (profile)
            {
                case BrowserProfile.Curl:
                    return new CurlTlsHello(crypto, serverName, validateCertificate);
                case BrowserProfile.Firefox:
                    return new FirefoxTlsHello(crypto, serverName, validateCertificate);
                case BrowserProfile.Chrome:
                    return new ChromeTlsHello(crypto, serverName, validateCertificate);
                case BrowserProfile.Safari:
                    return new SafariTlsHello(crypto, serverName, validateCertificate);
                default:
                    throw new NotSupportedException("暂未实现 " + profile + " 的 TLS 指纹");
            }
        }

        /// <summary>关闭底层网络流、TLS 协议与 TCP 连接。</summary>
        public void Dispose()
        {
            _cancellationRegistration.Dispose();
            try { Protocol?.Stream?.Dispose(); } catch { }
            try { _proxyProtocol?.Stream?.Dispose(); } catch { }
            _networkStream?.Dispose();
            _tcpClient?.Dispose();
        }
    }
}
