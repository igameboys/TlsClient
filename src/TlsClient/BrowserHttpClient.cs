using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TlsClient.Internal;

namespace TlsClient
{
    /// <summary>
    /// 浏览器风格的高层 HTTP 客户端：按 <see cref="BrowserProfile"/> 选择对应指纹与请求头风格，
    /// 负责重定向、Cookie 合并以及同步/异步调用。
    /// 可直接使用预设实例：<see cref="Firefox"/>、<see cref="Chrome"/>、<see cref="Safari"/>。
    /// </summary>
    public sealed class BrowserHttpClient
    {
        private readonly BrowserProfileDefinition _profile;

        /// <summary>当前客户端使用的浏览器配置。</summary>
        public BrowserProfile Profile => _profile.Profile;

        /// <summary>当前浏览器配置的默认 User-Agent。</summary>
        public string DefaultUserAgent => _profile.DefaultUserAgent;

        private BrowserHttpClient(BrowserProfileDefinition profile)
        {
            _profile = profile;
        }

        /// <summary>Firefox 客户端（Firefox 146 指纹）。</summary>
        public static BrowserHttpClient Firefox { get; } = new BrowserHttpClient(BrowserProfiles.Firefox);

        /// <summary>Chrome 客户端（Chrome 120 指纹）。</summary>
        public static BrowserHttpClient Chrome { get; } = new BrowserHttpClient(BrowserProfiles.Chrome);

        /// <summary>Safari 客户端（Safari 16 指纹）。</summary>
        public static BrowserHttpClient Safari { get; } = new BrowserHttpClient(BrowserProfiles.Safari);

        /// <summary>按浏览器配置获取对应的高层客户端实例。</summary>
        public static BrowserHttpClient For(BrowserProfile profile)
        {
            switch (profile)
            {
                case BrowserProfile.Firefox:
                    return Firefox;
                case BrowserProfile.Chrome:
                    return Chrome;
                case BrowserProfile.Safari:
                    return Safari;
                default:
                    throw new NotSupportedException("该浏览器配置不支持高层客户端: " + profile);
            }
        }

        /// <summary>同步获取响应文本；网络或代理异常时返回空字符串。</summary>
        public string GetContent(
            string url,
            IEnumerable<KeyValuePair<string, string>> headers = null)
        {
            return BrowserHttpExecutor.GetContent(_profile, url, headers);
        }

        /// <summary>同步带代理获取响应文本；网络或代理异常时返回空字符串。</summary>
        /// <param name="url">请求地址（仅支持 https）。</param>
        /// <param name="headers">可选请求头，会自动转换为当前浏览器风格。</param>
        /// <param name="proxy">代理地址（http/https/socks5/socks5h）；为空时直连。</param>
        public string GetContent(
            string url,
            IEnumerable<KeyValuePair<string, string>> headers,
            string proxy)
        {
            return BrowserHttpExecutor.GetContent(_profile, url, headers, proxy);
        }

        /// <summary>异步获取响应文本；网络或代理异常时返回空字符串。</summary>
        public Task<string> GetContentAsync(
            string url,
            IEnumerable<KeyValuePair<string, string>> headers = null)
        {
            return BrowserHttpExecutor.GetContentAsync(_profile, url, headers);
        }

        /// <summary>异步带代理获取响应文本；网络或代理异常时返回空字符串。</summary>
        public Task<string> GetContentAsync(
            string url,
            IEnumerable<KeyValuePair<string, string>> headers,
            string proxy)
        {
            return BrowserHttpExecutor.GetContentAsync(_profile, url, headers, proxy);
        }

        /// <summary>
        /// 同步发送请求并返回完整响应；网络或代理异常时返回 null。
        /// 返回的 <see cref="HttpResponse.Cookie"/> 为合并后的 Cookie。
        /// </summary>
        public HttpResponse GetResponse(
            string url,
            IEnumerable<KeyValuePair<string, string>> headers = null,
            string proxy = null)
        {
            return BrowserHttpExecutor.GetResponse(_profile, url, headers, proxy);
        }

        /// <summary>异步发送请求并返回完整响应；网络或代理异常时返回 null。</summary>
        public Task<HttpResponse> GetResponseAsync(
            string url,
            IEnumerable<KeyValuePair<string, string>> headers = null,
            string proxy = null)
        {
            return BrowserHttpExecutor.GetResponseAsync(_profile, url, headers, proxy);
        }
    }
}
