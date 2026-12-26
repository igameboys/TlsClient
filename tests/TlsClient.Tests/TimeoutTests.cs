using System.Net;
using System.Threading;
using TlsClient.Internal;
using Xunit;

namespace TlsClient.Tests
{
    /// <summary>验证整体超时链接令牌的取消与传播行为。</summary>
    public sealed class TimeoutTests
    {
        [Fact]
        public void CreateTimeoutSource_CancelsAfterTimeout()
        {
            using (CancellationTokenSource source = TlsHttpSender.CreateTimeoutSource(30, CancellationToken.None))
            {
                Assert.False(source.IsCancellationRequested);
                Assert.True(source.Token.WaitHandle.WaitOne(1000));
                Assert.True(source.IsCancellationRequested);
            }
        }

        [Fact]
        public void CreateTimeoutSource_PropagatesCallerCancellation()
        {
            using (var caller = new CancellationTokenSource())
            using (CancellationTokenSource source = TlsHttpSender.CreateTimeoutSource(0, caller.Token))
            {
                caller.Cancel();
                Assert.True(source.IsCancellationRequested);
            }
        }

        [Fact]
        public void CreateTimeoutSource_ZeroTimeoutDoesNotCancel()
        {
            using (CancellationTokenSource source = TlsHttpSender.CreateTimeoutSource(0, CancellationToken.None))
            {
                Assert.False(source.IsCancellationRequested);
            }
        }

        [Fact]
        public void DnsResolver_ReturnsIpLiteralWithoutLookup()
        {
            Assert.Equal(IPAddress.Loopback, DnsResolver.Resolve("127.0.0.1", 10));
            Assert.Equal(IPAddress.IPv6Loopback, DnsResolver.Resolve("::1", 10));
        }
    }
}
