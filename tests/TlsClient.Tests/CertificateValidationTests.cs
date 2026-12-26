using BouncyCastleOrdered.Security;
using BouncyCastleOrdered.Tls;
using BouncyCastleOrdered.Tls.Crypto.Impl.BC;
using System.Collections.Generic;
using TlsClient.Tls;
using Xunit;

namespace TlsClient.Tests
{
    /// <summary>验证严格证书主机名匹配与代理/目标 TLS 客户端配置。</summary>
    public sealed class CertificateValidationTests
    {
        [Fact]
        public void MatchesHost_AcceptsExactAndSingleLabelWildcard()
        {
            Assert.True(StrictCertificateAuthentication.MatchesHost("example.com", "example.com"));
            Assert.True(StrictCertificateAuthentication.MatchesHost("*.example.com", "api.example.com"));
            Assert.True(StrictCertificateAuthentication.MatchesHost("*.EXAMPLE.COM", "A.Example.Com"));
        }

        [Fact]
        public void MatchesHost_RejectsMultiLabelWildcardAndIpSpoofing()
        {
            Assert.False(StrictCertificateAuthentication.MatchesHost("*.example.com", "a.b.example.com"));
            Assert.False(StrictCertificateAuthentication.MatchesHost("*.example.com", "example.com"));
            Assert.False(StrictCertificateAuthentication.MatchesHost("*.1.2.3.4", "10.1.2.3.4"));
            Assert.False(StrictCertificateAuthentication.MatchesHost("example.com", "evil.com"));
            Assert.False(StrictCertificateAuthentication.MatchesHost("", "example.com"));
        }

        [Fact]
        public void ProxyTlsHello_UsesGenericExtensionsWithoutBrowserFingerprint()
        {
            var hello = new ProxyTlsHello(new BcTlsCrypto(new SecureRandom()), "proxy.example.com", false);

            IDictionary<int, byte[]> extensions = hello.GetClientExtensions();
            Assert.Equal(3, extensions.Count);
            Assert.True(extensions.ContainsKey(0));
            Assert.True(extensions.ContainsKey(23));
            Assert.True(extensions.ContainsKey(65281));
            Assert.False(extensions.ContainsKey(17513)); // ALPS 为 Chrome 专属扩展
            Assert.Single(hello.GetProtocolVersions());
            Assert.Equal(ProtocolVersion.TLSv12, hello.GetProtocolVersions()[0]);
            Assert.IsType<AcceptAllAuthentication>(hello.GetAuthentication());
        }

        [Fact]
        public void ProxyTlsHello_StrictModeUsesStrictAuthentication()
        {
            var hello = new ProxyTlsHello(new BcTlsCrypto(new SecureRandom()), "proxy.example.com", true);
            Assert.IsType<StrictCertificateAuthentication>(hello.GetAuthentication());
        }

        [Fact]
        public void BrowserTlsHello_StrictModeUsesStrictAuthentication()
        {
            var crypto = new BcTlsCrypto(new SecureRandom());
            Assert.IsType<StrictCertificateAuthentication>(new FirefoxTlsHello(crypto, "example.com", true).GetAuthentication());
            Assert.IsType<AcceptAllAuthentication>(new FirefoxTlsHello(crypto, "example.com").GetAuthentication());
            Assert.IsType<StrictCertificateAuthentication>(new ChromeTlsHello(crypto, "example.com", true).GetAuthentication());
            Assert.IsType<StrictCertificateAuthentication>(new SafariTlsHello(crypto, "example.com", true).GetAuthentication());
            Assert.IsType<StrictCertificateAuthentication>(new CurlTlsHello(crypto, "example.com", true).GetAuthentication());
        }
    }
}
