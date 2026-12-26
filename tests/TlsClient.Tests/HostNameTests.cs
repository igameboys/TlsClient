using System;
using System.Text;
using TlsClient.Internal;
using Xunit;

namespace TlsClient.Tests
{
    /// <summary>验证国际化域名在 SNI、Host 与代理目标中的 ASCII/punycode 转换。</summary>
    public sealed class HostNameTests
    {
        [Fact]
        public void ToAsciiHost_ConvertsUnicodeDomainToPunycode()
        {
            Assert.Equal("xn--fsqu00a.xn--0zwm56d", TlsHelloBuilder.ToAsciiHost("例子.测试"));
            Assert.Equal("example.com", TlsHelloBuilder.ToAsciiHost("example.com"));
            Assert.Equal("127.0.0.1", TlsHelloBuilder.ToAsciiHost("127.0.0.1"));
            Assert.Equal("::1", TlsHelloBuilder.ToAsciiHost("::1"));
        }

        [Fact]
        public void BuildServerNameExtension_EncodesPunycodeWithoutQuestionMarks()
        {
            byte[] extension = TlsHelloBuilder.BuildServerNameExtension("例子.测试");
            string encodedName = Encoding.ASCII.GetString(extension, 5, extension.Length - 5);

            Assert.Equal("xn--fsqu00a.xn--0zwm56d", encodedName);
            Assert.DoesNotContain("?", encodedName);
            Assert.Equal(extension.Length - 2, (extension[0] << 8) | extension[1]);
        }

        [Fact]
        public void IdnUri_HostMapsToPunycodeViaToAsciiHost()
        {
            var uri = new Uri("https://例子.测试/path");
            Assert.Equal("xn--fsqu00a.xn--0zwm56d", TlsHelloBuilder.ToAsciiHost(uri.Host));
        }
    }
}
