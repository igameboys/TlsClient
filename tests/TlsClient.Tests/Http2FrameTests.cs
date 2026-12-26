using System;
using System.IO;
using TlsClient.Http;
using Xunit;

namespace TlsClient.Tests
{
    /// <summary>验证 HTTP/2 控制帧的字节布局，防止帧头长度或偏移回归。</summary>
    public sealed class Http2FrameTests
    {
        [Fact]
        public void BuildWindowUpdateFrame_ContainsTwoValidFrames()
        {
            byte[] frame = Http2Connection.BuildWindowUpdateFrame(65536);
            Assert.Equal(26, frame.Length);
            // 第一帧：连接级（流 0），长度 4、类型 0x08、增量 0x00010000
            Assert.Equal(new byte[] { 0, 0, 4, 0x08, 0, 0, 0, 0, 0 }, Slice(frame, 0, 9));
            Assert.Equal(new byte[] { 0, 1, 0, 0 }, Slice(frame, 9, 4));
            // 第二帧：流级（流 1），长度 4、类型 0x08、增量相同
            Assert.Equal(new byte[] { 0, 0, 4, 0x08, 0, 0, 0, 0, 1 }, Slice(frame, 13, 9));
            Assert.Equal(new byte[] { 0, 1, 0, 0 }, Slice(frame, 22, 4));
        }

        [Theory]
        [InlineData(16385, 0x0, 0x0)]    // 超过默认 SETTINGS_MAX_FRAME_SIZE
        [InlineData(7, 0x6, 0x0)]        // PING 必须为 8 字节
        [InlineData(6, 0x4, 0x1)]        // SETTINGS ACK 必须无载荷
        [InlineData(7, 0x4, 0x0)]        // SETTINGS 载荷必须是 6 的倍数
        [InlineData(3, 0x8, 0x0)]        // WINDOW_UPDATE 必须为 4 字节
        [InlineData(6, 0x7, 0x0)]        // GOAWAY 至少 8 字节
        public void ValidateFrameHeader_RejectsInvalidLengths(int length, int type, int flags)
        {
            Assert.Throws<IOException>(() => Http2Connection.ValidateFrameHeader(length, type, flags));
        }

        [Fact]
        public void ValidateFrameHeader_AcceptsDefaultMaxAndControlFrames()
        {
            Http2Connection.ValidateFrameHeader(16384, 0x0, 0x0); // DATA 上限
            Http2Connection.ValidateFrameHeader(0, 0x4, 0x1);     // SETTINGS ACK
            Http2Connection.ValidateFrameHeader(8, 0x6, 0x1);     // PING ACK
            Http2Connection.ValidateFrameHeader(12, 0x4, 0x0);    // SETTINGS 两个条目
        }

        [Fact]
        public void BuildPingAckFrame_SetsLengthAndCopiesPayload()
        {
            byte[] ping = { 1, 2, 3, 4, 5, 6, 7, 8 };
            byte[] frame = Http2Connection.BuildPingAckFrame(ping);
            Assert.Equal(new byte[] { 0, 0, 8, 0x06, 0x01, 0, 0, 0, 0 }, Slice(frame, 0, 9));
            Assert.Equal(ping, Slice(frame, 9, 8));
        }

        private static byte[] Slice(byte[] source, int offset, int length)
        {
            var result = new byte[length];
            Buffer.BlockCopy(source, offset, result, 0, length);
            return result;
        }
    }
}
