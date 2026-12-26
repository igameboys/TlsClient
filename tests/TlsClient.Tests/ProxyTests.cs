using System;
using System.IO;
using System.Text;
using TlsClient.Proxy;
using Xunit;

namespace TlsClient.Tests
{
    /// <summary>验证 HTTP/SOCKS5 代理握手的关键行为。</summary>
    public sealed class ProxyTests
    {
        [Fact]
        public void HttpProxy_PreservesBytesAfterConnectHeader()
        {
            const string response = "HTTP/1.1 200 Connection Established\r\n\r\nEXTRA_DATA";
            using (var stream = new MemoryStream(Encoding.ASCII.GetBytes(response)))
            {
                Stream tunnel = HttpProxy.ReadAndValidateResponse(stream);
                using (var reader = new StreamReader(tunnel, Encoding.ASCII))
                    Assert.Equal("EXTRA_DATA", reader.ReadToEnd());
            }
        }

        [Fact]
        public void HttpProxy_RejectsNonSuccessConnect()
        {
            const string response = "HTTP/1.1 407 Proxy Authentication Required\r\n\r\n";
            using (var stream = new MemoryStream(Encoding.ASCII.GetBytes(response)))
                Assert.Throws<IOException>(() => HttpProxy.ReadAndValidateResponse(stream));
        }

        [Fact]
        public void Socks5_WithCredentials_OffersOnlyUserPassAuth()
        {
            Socks5Proxy proxy = Socks5Proxy.Parse("socks5h://user:pass@127.0.0.1:1080");
            // 预置代理响应：版本 5、选择用户名密码认证 0x02，随后认证成功 0x01 0x00
            using (var stream = new ScriptedStream(new byte[] { 0x05, 0x02, 0x01, 0x00 }))
            {
                proxy.NegotiateAuth(stream);
                // 前 3 字节为 greeting：0x05, NMETHODS=1, 0x02；不得通告 NoAuth(0x00)
                Assert.Equal(new byte[] { 0x05, 0x01, 0x02 }, Slice(stream.Sent, 0, 3));
                Assert.Contains((byte)0x02, stream.Sent);
            }
        }

        /// <summary>测试用双向流：读取预置响应，单独记录客户端写出的字节。</summary>
        private sealed class ScriptedStream : Stream
        {
            private readonly MemoryStream _response;
            private readonly MemoryStream _sent = new MemoryStream();

            public ScriptedStream(byte[] response)
            {
                _response = new MemoryStream(response);
            }

            public byte[] Sent => _sent.ToArray();
            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => true;
            public override long Length => throw new NotSupportedException();
            public override long Position
            {
                get => throw new NotSupportedException();
                set => throw new NotSupportedException();
            }

            public override int Read(byte[] buffer, int offset, int count) => _response.Read(buffer, offset, count);
            public override void Write(byte[] buffer, int offset, int count) => _sent.Write(buffer, offset, count);
            public override void Flush() { }
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
        }

        private static byte[] Slice(byte[] source, int offset, int length)
        {
            var result = new byte[length];
            Buffer.BlockCopy(source, offset, result, 0, length);
            return result;
        }
    }
}
