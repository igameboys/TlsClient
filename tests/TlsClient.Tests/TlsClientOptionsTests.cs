using System;
using TlsClient.Internal;
using Xunit;

namespace TlsClient.Tests
{
    /// <summary>验证不可变配置、实例会话与高层客户端实例选项。</summary>
    public sealed class TlsClientOptionsTests
    {
        [Fact]
        public void WithMethods_ReturnNewImmutableInstance()
        {
            TlsClientOptions original = TlsClientOptions.Default;
            TlsClientOptions updated = original
                .WithProxy("http://127.0.0.1:8080")
                .WithTimeout(5000)
                .WithCertificateValidation(true)
                .WithErrorLogger(_ => { });

            Assert.Null(original.Proxy);
            Assert.Equal(TlsClientOptions.DefaultTimeoutMilliseconds, original.TimeoutMilliseconds);
            Assert.False(original.ValidateServerCertificate);
            Assert.Equal("http://127.0.0.1:8080", updated.Proxy);
            Assert.Equal(5000, updated.TimeoutMilliseconds);
            Assert.True(updated.ValidateServerCertificate);
            Assert.NotNull(updated.ErrorLogger);
        }

        [Fact]
        public void Constructor_RejectsNegativeTimeout()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new TlsClientOptions(timeoutMilliseconds: -1));
        }

        [Fact]
        public void ToConnectionOptions_PerRequestProxyOverridesInstanceProxy()
        {
            var options = new TlsClientOptions("http://default:8080", 1234, true);
            ConnectionOptions inherited = options.ToConnectionOptions(null);
            ConnectionOptions overridden = options.ToConnectionOptions("socks5h://other:1080");

            Assert.Equal("http://default:8080", inherited.Proxy);
            Assert.Equal(1234, inherited.TimeoutMilliseconds);
            Assert.True(inherited.ValidateServerCertificate);
            Assert.Equal("socks5h://other:1080", overridden.Proxy);
        }

        [Fact]
        public void Sessions_KeepIndependentOptions()
        {
            var strict = new TlsClientSession(new TlsClientOptions(validateServerCertificate: true));
            var relaxed = new TlsClientSession();
            BrowserHttpClient browser = BrowserHttpClient.Create(BrowserProfile.Chrome,
                new TlsClientOptions(validateServerCertificate: true));

            Assert.True(strict.Options.ValidateServerCertificate);
            Assert.False(relaxed.Options.ValidateServerCertificate);
            Assert.Equal(BrowserProfile.Chrome, browser.Profile);
            Assert.True(browser.Options.ValidateServerCertificate);
            Assert.Null(BrowserHttpClient.Chrome.Options);
        }
    }
}
