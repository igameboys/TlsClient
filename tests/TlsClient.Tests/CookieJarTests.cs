using System;
using System.Collections.Generic;
using TlsClient.Internal;
using Xunit;

namespace TlsClient.Tests
{
    /// <summary>验证 Cookie 作用域、合并、过期删除与请求头同步。</summary>
    public sealed class CookieJarTests
    {
        private static readonly Uri DefaultUri = new Uri("https://example.com/");

        [Fact]
        public void MergeResponseCookies_RemovesExpiredCookies()
        {
            var jar = new CookieJar(DefaultUri, "token=abc; sid=1");
            var response = new HttpResponse(
                200, "OK", new Dictionary<string, string>(), "", null,
                new[] { "token=; Max-Age=0; Path=/", "sid=x; Expires=Thu, 01 Jan 1970 00:00:00 GMT; Path=/", "theme=dark; Path=/" });

            jar.MergeResponseCookies(response, DefaultUri);

            Assert.Equal("theme=dark", jar.ToHeaderValue(DefaultUri));
        }

        [Fact]
        public void ApplyToHeaders_RemovesCookieHeaderWhenJarIsEmpty()
        {
            var jar = new CookieJar(DefaultUri, "a=1");
            var headers = new List<KeyValuePair<string, string>> { new("cookie", "a=1") };

            jar.Clear();
            jar.ApplyToHeaders(headers, DefaultUri);

            Assert.DoesNotContain(headers, h => h.Key.Equals("cookie", StringComparison.OrdinalIgnoreCase));
        }

        [Fact]
        public void AddFromCookieHeader_OverwritesSameName()
        {
            var jar = new CookieJar(DefaultUri, "a=1; b=2; a=3");
            Assert.Equal("a=3; b=2", jar.ToHeaderValue(DefaultUri));
        }

        [Fact]
        public void SetCookie_RespectsDomainScope()
        {
            var jar = new CookieJar(new Uri("https://a.example.com/login"), null);
            var response = new HttpResponse(200, "OK", new Dictionary<string, string>(), "", null,
                new[] { "sid=1; Domain=example.com; Path=/" });

            jar.MergeResponseCookies(response, new Uri("https://a.example.com/login"));

            Assert.Equal("sid=1", jar.ToHeaderValue(new Uri("https://b.example.com/api")));
            Assert.Equal("sid=1", jar.ToHeaderValue(new Uri("https://example.com/")));
            Assert.Equal("", jar.ToHeaderValue(new Uri("https://evil.com/")));
        }

        [Fact]
        public void SetCookie_IgnoresForeignDomainAndFallsBackToHostOnly()
        {
            var origin = new Uri("https://a.example.com/");
            var jar = new CookieJar(origin, null);
            var response = new HttpResponse(200, "OK", new Dictionary<string, string>(), "", null,
                new[] { "sid=1; Domain=evil.com; Path=/" });

            jar.MergeResponseCookies(response, origin);

            Assert.Equal("sid=1", jar.ToHeaderValue(origin));
            Assert.Equal("", jar.ToHeaderValue(new Uri("https://evil.com/")));
        }

        [Fact]
        public void SetCookie_RespectsPathBoundary()
        {
            var origin = new Uri("https://example.com/app/login");
            var jar = new CookieJar(origin, null);
            var response = new HttpResponse(200, "OK", new Dictionary<string, string>(), "", null,
                new[] { "p=1; Path=/app" });

            jar.MergeResponseCookies(response, origin);

            Assert.Equal("p=1", jar.ToHeaderValue(new Uri("https://example.com/app/page")));
            Assert.Equal("", jar.ToHeaderValue(new Uri("https://example.com/app2")));
            Assert.Equal("", jar.ToHeaderValue(new Uri("https://example.com/other")));
        }

        [Fact]
        public void SecureCookie_OnlySentOverHttps()
        {
            var origin = new Uri("https://example.com/");
            var jar = new CookieJar(origin, null);
            var response = new HttpResponse(200, "OK", new Dictionary<string, string>(), "", null,
                new[] { "s=1; Path=/; Secure" });

            jar.MergeResponseCookies(response, origin);

            Assert.Equal("s=1", jar.ToHeaderValue(origin));
            Assert.Equal("", jar.ToHeaderValue(new Uri("http://example.com/")));
        }
    }
}
