using System.Collections.Generic;
using TlsClient.Internal;
using Xunit;

namespace TlsClient.Tests
{
    /// <summary>验证浏览器请求头规范化、去重与默认头补全。</summary>
    public sealed class BrowserProfileDefinitionTests
    {
        [Fact]
        public void BuildHeaders_DeduplicatesCookiesAndNormalizesValues()
        {
            BrowserProfileDefinition profile = BrowserProfiles.Firefox;
            var input = new List<KeyValuePair<string, string>>
            {
                new("Cookie", "a=1"),
                new("cookie", "b=2"),
                new("user-agent", "spoofed"),
                new("accept-language", "zh-CN")
            };

            List<KeyValuePair<string, string>> headers = profile.BuildHeaders(input);

            int cookieCount = 0;
            string cookieValue = null;
            foreach (var header in headers)
            {
                if (header.Key.Equals("cookie", System.StringComparison.OrdinalIgnoreCase))
                {
                    cookieCount++;
                    cookieValue = header.Value;
                }
            }
            Assert.Equal(1, cookieCount);
            Assert.Equal("a=1; b=2", cookieValue);
            // 显式传入的 User-Agent 应保留，Accept-Language 仍按浏览器默认值规范化
            Assert.Single(headers, h => h.Key == "user-agent" && h.Value == "spoofed");
            Assert.Single(headers, h => h.Key == "accept-language" && h.Value == profile.DefaultAcceptLanguage);
        }

        [Fact]
        public void BuildHeaders_EmptyUserAgentFallsBackToDefault()
        {
            BrowserProfileDefinition profile = BrowserProfiles.Chrome;
            var input = new List<KeyValuePair<string, string>> { new("user-agent", "   ") };

            List<KeyValuePair<string, string>> headers = profile.BuildHeaders(input);

            Assert.Single(headers, h => h.Key == "user-agent" && h.Value == profile.DefaultUserAgent);
        }

        [Fact]
        public void BuildHeaders_FillsMissingDefaults()
        {
            BrowserProfileDefinition profile = BrowserProfiles.Firefox;

            List<KeyValuePair<string, string>> headers = profile.BuildHeaders(null);

            Assert.Contains(headers, h => h.Key == "user-agent" && h.Value == profile.DefaultUserAgent);
            Assert.Contains(headers, h => h.Key == "accept-language" && h.Value == profile.DefaultAcceptLanguage);
            Assert.Contains(headers, h => h.Key == "accept-encoding" && h.Value == profile.DefaultAcceptEncoding);
        }

        [Fact]
        public void BuildHeaders_ChromeAddsClientHints()
        {
            BrowserProfileDefinition profile = BrowserProfiles.Chrome;

            List<KeyValuePair<string, string>> headers = profile.BuildHeaders(null);

            Assert.Contains(headers, h => h.Key == "sec-ch-ua");
            Assert.Contains(headers, h => h.Key == "sec-ch-ua-mobile");
            Assert.Contains(headers, h => h.Key == "sec-ch-ua-platform");
        }

        [Fact]
        public void BuildHeaders_FirefoxRemovesClientHints()
        {
            var input = new List<KeyValuePair<string, string>>
            {
                new("sec-ch-ua", "\"Chromium\";v=\"120\""),
                new("sec-ch-ua-mobile", "?0")
            };

            List<KeyValuePair<string, string>> headers = BrowserProfiles.Firefox.BuildHeaders(input);

            Assert.DoesNotContain(headers, h => h.Key.StartsWith("sec-ch-ua", System.StringComparison.Ordinal));
        }
    }
}
