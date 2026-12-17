using System.Collections.Generic;

namespace TlsClient.Internal
{
    /// <summary>
    /// 预设浏览器配置集合：集中维护 Firefox / Chrome / Safari 的默认 UA 与请求头参数。
    /// </summary>
    internal static class BrowserProfiles
    {
        public const string FirefoxUserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:146.0) Gecko/20100101 Firefox/146.0";
        public const string ChromeUserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36";
        public const string SafariUserAgent = "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/16.6 Safari/605.1.15";

        private const string FirefoxAccept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/avif,image/webp,image/png,image/svg+xml,*/*;q=0.8";
        private const string ChromeAccept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/avif,image/webp,image/apng,*/*;q=0.8,application/signed-exchange;v=b3;q=0.7";
        private const string SafariAccept = "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8";
        private const string DefaultAcceptEncoding = "gzip, deflate, br";

        /// <summary>Firefox 146 配置。</summary>
        public static readonly BrowserProfileDefinition Firefox = new BrowserProfileDefinition(
            BrowserProfile.Firefox, FirefoxUserAgent, FirefoxAccept, "en-US,en;q=0.5", DefaultAcceptEncoding, true);

        /// <summary>Chrome 120 配置（自动补充 sec-ch-ua* 客户端提示头）。</summary>
        public static readonly BrowserProfileDefinition Chrome = new BrowserProfileDefinition(
            BrowserProfile.Chrome, ChromeUserAgent, ChromeAccept, "en-US,en;q=0.9", DefaultAcceptEncoding, false,
            new KeyValuePair<string, string>("sec-ch-ua", "\"Not_A Brand\";v=\"8\", \"Chromium\";v=\"120\", \"Google Chrome\";v=\"120\""),
            new KeyValuePair<string, string>("sec-ch-ua-mobile", "?0"),
            new KeyValuePair<string, string>("sec-ch-ua-platform", "\"Windows\""));

        /// <summary>Safari 16 配置。</summary>
        public static readonly BrowserProfileDefinition Safari = new BrowserProfileDefinition(
            BrowserProfile.Safari, SafariUserAgent, SafariAccept, "en-US,en;q=0.9", DefaultAcceptEncoding, true);
    }
}
