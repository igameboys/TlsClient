using TlsClient.Http;
using TlsClient.Internal;
using Xunit;

namespace TlsClient.Tests
{
    /// <summary>验证 HTTP/2 指纹配置与 Chromium HEADERS 优先级字段。</summary>
    public sealed class Http2ProfileTests
    {
        [Fact]
        public void Chrome_UsesPriorityFlagWhileFirefoxAndSafariDoNot()
        {
            Assert.True(Http2Profile.Chrome.UsePriority);
            Assert.False(Http2Profile.Firefox.UsePriority);
            Assert.False(Http2Profile.Safari.UsePriority);
        }

        [Fact]
        public void BuildPriorityHeaderBlock_MatchesRfc7540ChromiumValues()
        {
            byte[] hpack = { 0x82, 0x84 };
            byte[] payload = Http2Client.BuildPriorityHeaderBlock(hpack);

            // exclusive=1 + depends_on=0 + weight=256(0xFF)
            Assert.Equal(new byte[] { 0x80, 0x00, 0x00, 0x00, 0xFF, 0x82, 0x84 }, payload);
        }
    }
}
