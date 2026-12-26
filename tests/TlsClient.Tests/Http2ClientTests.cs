using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TlsClient.Http;
using Xunit;

namespace TlsClient.Tests
{
    /// <summary>验证 HTTP/2 帧处理的边界校验、流量控制与状态解析。</summary>
    public sealed class Http2ClientTests
    {
        private const int FlagEndStream = 0x1;
        private const int FlagPadded = 0x8;
        private const int FlagPriority = 0x20;

        [Fact]
        public void ProcessData_WithPadding_UpdatesWindowByEntirePayload()
        {
            var emitted = new List<byte[]>();
            var connection = new Http2Connection(data => emitted.Add(data));
            var state = new Http2ResponseState();
            // pad-length=2，实际数据 "ab"，整帧载荷共 5 字节
            byte[] payload = { 2, (byte)'a', (byte)'b', 0, 0 };
            var frame = new Http2Frame { Type = 0x0, Flags = FlagPadded, StreamId = 1, Payload = payload };

            Http2Client.ProcessData(connection, frame, state);

            Assert.Equal("ab", Encoding.UTF8.GetString(state.Body.ToArray()));
            Assert.False(state.EndStream);
            Assert.Single(emitted);
            // RFC 7540 §6.9.1：窗口增量必须覆盖 padding，即整帧载荷长度 5
            Assert.Equal(5, ReadUInt32(emitted[0], 9));
            Assert.Equal(5, ReadUInt32(emitted[0], 22));
        }

        [Fact]
        public void ProcessData_WithInvalidPadding_Throws()
        {
            var connection = new Http2Connection(_ => { });
            var frame = new Http2Frame { Type = 0x0, Flags = FlagPadded, StreamId = 1, Payload = new byte[] { 10, 1 } };
            Assert.Throws<IOException>(() => Http2Client.ProcessData(connection, frame, new Http2ResponseState()));
        }

        [Fact]
        public void ProcessHeaders_WithIncompletePriority_Throws()
        {
            var frame = new Http2Frame
            {
                Type = 0x1,
                Flags = FlagPriority,
                StreamId = 1,
                Payload = new byte[] { 0, 0, 0, 0 } // priority 需要 5 字节
            };
            Assert.Throws<IOException>(() => Http2Client.ProcessHeaders(frame, new Http2ResponseState()));
        }

        [Fact]
        public void ProcessFrame_GoAwayBeforeEndStream_Throws()
        {
            var connection = new Http2Connection(_ => { });
            var frame = new Http2Frame { Type = 0x7, Flags = 0, StreamId = 0, Payload = Array.Empty<byte>() };
            Assert.Throws<IOException>(() => Http2Client.ProcessFrame(connection, frame, new Http2ResponseState()));
        }

        [Fact]
        public void ApplyStatus_IgnoresInformationalStatus()
        {
            var state = new Http2ResponseState();
            state.ApplyStatus("103");
            state.ApplyStatus("200");
            Assert.Equal(200, state.StatusCode);
            Assert.Throws<IOException>(() => state.ApplyStatus("999"));
        }

        [Fact]
        public void ProcessData_EndStream_DoesNotSendWindowUpdate()
        {
            var emitted = new List<byte[]>();
            var connection = new Http2Connection(data => emitted.Add(data));
            var frame = new Http2Frame { Type = 0x0, Flags = FlagEndStream, StreamId = 1, Payload = new byte[] { 1, 2 } };

            Http2Client.ProcessData(connection, frame, new Http2ResponseState());

            Assert.Empty(emitted);
        }

        private static int ReadUInt32(byte[] buffer, int offset)
        {
            return (buffer[offset] << 24) | (buffer[offset + 1] << 16)
                | (buffer[offset + 2] << 8) | buffer[offset + 3];
        }
    }
}
