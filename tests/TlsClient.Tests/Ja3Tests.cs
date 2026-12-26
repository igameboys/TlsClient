using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TlsClient.Internal;
using Xunit;

namespace TlsClient.Tests
{
    /// <summary>本地抓包断言各 profile 的 TLS ClientHello JA3 指纹，确保精确扩展顺序不回归。</summary>
    public sealed class Ja3Tests
    {
        private static readonly Dictionary<BrowserProfile, string> ExpectedJa3 = new Dictionary<BrowserProfile, string>
        {
            [BrowserProfile.Curl] =
                "771,49196-49195-49200-49199-159-158-49188-49187-49192-49191-49162-49161-49172-49171-157-156-61-60-53-47-10," +
                "0-10-11-13-35-16-23-65281,29-23-24,0",
            [BrowserProfile.Firefox] =
                "771,4865-4867-4866-49195-49199-52393-52392-49196-49200-49162-49161-49171-49172-51-57-47-53-10," +
                "0-23-65281-10-11-35-16-5-51-43-13-45-28-21,29-23-24-25-256-257,0",
            [BrowserProfile.Chrome] =
                "771,4865-4866-4867-49195-49199-49196-49200-52393-52392-49171-49172-156-157-47-53," +
                "0-23-65281-10-11-35-16-5-13-18-51-45-43-27-17513-21,29-23-24,0",
            [BrowserProfile.Safari] =
                "771,4865-4866-4867-49196-49195-52393-49200-49199-52392-49162-49161-49172-49171-157-156-53-47-49160-49170-10," +
                "0-23-65281-10-11-16-5-13-18-51-45-43-27-21,29-23-24-25,0"
        };

        private static readonly Dictionary<BrowserProfile, string> ExpectedJa3Hash = new Dictionary<BrowserProfile, string>
        {
            [BrowserProfile.Curl] = "74954a0c86284d0d6e1c4efefe92b521",
            [BrowserProfile.Firefox] = "b20b44b18b853ef29ab773e921b03422",
            [BrowserProfile.Chrome] = "cd08e31494f9531f560d64c695473da9",
            [BrowserProfile.Safari] = "773906b0efdefa24a7f2b8eb6985bf37"
        };

        [Theory]
        [InlineData(BrowserProfile.Curl)]
        [InlineData(BrowserProfile.Firefox)]
        [InlineData(BrowserProfile.Chrome)]
        [InlineData(BrowserProfile.Safari)]
        public async Task Profile_EmitsExactJa3(BrowserProfile profile)
        {
            byte[] hello = await CaptureClientHelloAsync(profile);
            string ja3 = ParseJa3(hello);

            Assert.Equal(ExpectedJa3[profile], ja3);
            Assert.Equal(ExpectedJa3Hash[profile], ComputeMd5(ja3));
        }

        /// <summary>启动本地监听并捕获指定 profile 发出的第一条 ClientHello 消息体。</summary>
        private static async Task<byte[]> CaptureClientHelloAsync(BrowserProfile profile)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            using var cts = new CancellationTokenSource(3000);
            Task<TcpClient> accept = listener.AcceptTcpClientAsync();
            Task client = Task.Run(() =>
            {
                try
                {
                    new TlsClientSession(new TlsClientOptions(timeoutMilliseconds: 2000))
                        .GetResponse($"https://127.0.0.1:{port}/", profile: profile, cancellationToken: cts.Token);
                }
                catch { }
            });

            try
            {
                TcpClient accepted = await Task.WhenAny(accept, Task.Delay(3000)) == accept ? await accept : null;
                Assert.NotNull(accepted);
                using (accepted)
                {
                    accepted.ReceiveTimeout = 2000;
                    NetworkStream stream = accepted.GetStream();
                    byte[] record = new byte[65536];
                    Assert.Equal(5, stream.Read(record, 0, 5));
                    int length = (record[3] << 8) | record[4];
                    int received = 0;
                    while (received < length)
                    {
                        int read = stream.Read(record, 5 + received, length - received);
                        if (read <= 0)
                            break;
                        received += read;
                    }
                    // 跳过 5 字节 TLS record 头 + 4 字节 handshake 头（type + 3 字节长度）
                    Assert.True(received >= 4);
                    return record.Skip(9).Take(received - 4).ToArray();
                }
            }
            finally
            {
                cts.Cancel();
                listener.Stop();
                await client;
            }
        }

        /// <summary>按 JA3 规范解析 ClientHello：version,ciphers,extensions,curves,point_formats。</summary>
        private static string ParseJa3(byte[] hello)
        {
            int position = 0;
            int version = ReadUInt16(hello, ref position);
            position += 32; // random
            int sessionIdLength = hello[position++];
            position += sessionIdLength;
            int cipherLength = ReadUInt16(hello, ref position);
            var ciphers = new List<int>();
            for (int i = 0; i < cipherLength; i += 2)
                ciphers.Add(ReadUInt16(hello, ref position));
            int compressionLength = hello[position++];
            position += compressionLength;

            var extensions = new List<int>();
            string curves = "", formats = "";
            if (position + 2 <= hello.Length)
            {
                int extensionsLength = ReadUInt16(hello, ref position);
                int end = Math.Min(hello.Length, position + extensionsLength);
                while (position + 4 <= end)
                {
                    int type = ReadUInt16(hello, ref position);
                    int dataLength = ReadUInt16(hello, ref position);
                    int dataEnd = Math.Min(end, position + dataLength);
                    extensions.Add(type);
                    if (type == 10 && position + 2 <= dataEnd)
                        curves = ReadUInt16List(hello, ref position, dataEnd);
                    else if (type == 11 && position + 1 <= dataEnd)
                        formats = ReadByteList(hello, ref position, dataEnd);
                    position = dataEnd;
                }
            }
            return $"{version},{string.Join("-", ciphers)},{string.Join("-", extensions)},{curves},{formats}";
        }

        private static string ReadUInt16List(byte[] data, ref int position, int end)
        {
            position += 2; // 跳过列表长度
            var values = new List<int>();
            while (position + 2 <= end)
                values.Add(ReadUInt16(data, ref position));
            return string.Join("-", values);
        }

        private static string ReadByteList(byte[] data, ref int position, int end)
        {
            int length = data[position++];
            var values = new List<int>();
            for (int i = 0; i < length && position < end; i++)
                values.Add(data[position++]);
            return string.Join("-", values);
        }

        private static int ReadUInt16(byte[] data, ref int position)
        {
            int value = (data[position] << 8) | data[position + 1];
            position += 2;
            return value;
        }

        private static string ComputeMd5(string text)
        {
            using (var md5 = MD5.Create())
                return BitConverter.ToString(md5.ComputeHash(Encoding.ASCII.GetBytes(text))).Replace("-", "").ToLowerInvariant();
        }
    }
}
