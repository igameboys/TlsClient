using BouncyCastleOrdered.Tls;
using System;
using System.IO;

namespace TlsClient.Http
{
    /// <summary>解析后的 HTTP/2 帧。</summary>
    internal sealed class Http2Frame
    {
        public int Type;
        public int Flags;
        public int StreamId;
        public byte[] Payload;
    }

    /// <summary>
    /// 对 BouncyCastle TLS 连接的读写封装：写整块应用数据，按长度读取帧头与载荷；
    /// 控制帧由静态纯函数构造，便于独立校验帧头长度、类型与流 ID。
    /// </summary>
    internal sealed class Http2Connection
    {
        // RFC 7540 §6.5.2：客户端未发送 SETTINGS_MAX_FRAME_SIZE(5) 时，服务端帧不得超过默认 16384 字节
        private const int DefaultMaxFrameSize = 16384;
        private static readonly byte[] SettingsAckFrame = { 0, 0, 0, 0x04, 0x01, 0, 0, 0, 0 };
        private readonly TlsClientProtocol _protocol;
        private readonly Action<byte[]> _writer;
        private readonly byte[] _frameHeader = new byte[9];

        /// <summary>绑定已握手的 TLS 协议实例。</summary>
        public Http2Connection(TlsClientProtocol protocol)
        {
            _protocol = protocol;
            _writer = WriteToProtocol;
        }

        /// <summary>以自定义写入器构造连接，供单元测试捕获发出的控制帧。</summary>
        /// <param name="writer">接收写出字节的回调。</param>
        internal Http2Connection(Action<byte[]> writer)
        {
            _writer = writer;
        }

        /// <summary>写出一段应用数据并立即 flush。</summary>
        public void Write(byte[] data)
        {
            _writer(data);
        }

        private void WriteToProtocol(byte[] data)
        {
            _protocol.WriteApplicationData(data, 0, data.Length);
            _protocol.Flush();
        }

        /// <summary>写出 SETTINGS ACK 帧（固定 9 字节）。</summary>
        public void WriteSettingsAck()
        {
            Write(SettingsAckFrame);
        }

        /// <summary>写出 PING ACK 帧（固定 17 字节，原样回传 8 字节 PING 载荷）。</summary>
        public void WritePingAck(byte[] pingPayload)
        {
            Write(BuildPingAckFrame(pingPayload));
        }

        /// <summary>一次写出连接级与流级 WINDOW_UPDATE 帧（固定 26 字节）。</summary>
        /// <param name="increment">窗口增量；调用方保证大于 0 且不超过 2^31-1。</param>
        public void WriteWindowUpdate(int increment)
        {
            Write(BuildWindowUpdateFrame(increment));
        }

        /// <summary>构造连续的连接级与流级 WINDOW_UPDATE 帧字节。</summary>
        /// <param name="increment">窗口增量，同时写入两个帧。</param>
        internal static byte[] BuildWindowUpdateFrame(int increment)
        {
            var frame = new byte[26];
            // 第一帧：连接级（流 ID 0），9 字节头 + 4 字节增量
            WriteFrameHeader(frame, 0, 0x08, 0, 0, 4);
            WriteUInt32(frame, 9, increment);
            // 第二帧：流级（流 ID 1），从索引 13 开始
            WriteFrameHeader(frame, 13, 0x08, 0, 1, 4);
            WriteUInt32(frame, 22, increment);
            return frame;
        }

        /// <summary>构造 PING ACK 帧字节。</summary>
        /// <param name="pingPayload">来自对端 PING 帧的 8 字节载荷。</param>
        internal static byte[] BuildPingAckFrame(byte[] pingPayload)
        {
            var frame = new byte[17];
            WriteFrameHeader(frame, 0, 0x06, 0x01, 0, 8);
            Buffer.BlockCopy(pingPayload, 0, frame, 9, 8);
            return frame;
        }

        /// <summary>在指定偏移写入 9 字节 HTTP/2 帧头。</summary>
        private static void WriteFrameHeader(byte[] buffer, int offset, int type, int flags, int streamId, int payloadLength)
        {
            buffer[offset] = (byte)(payloadLength >> 16);
            buffer[offset + 1] = (byte)(payloadLength >> 8);
            buffer[offset + 2] = (byte)payloadLength;
            buffer[offset + 3] = (byte)type;
            buffer[offset + 4] = (byte)flags;
            buffer[offset + 5] = (byte)((streamId >> 24) & 0x7F);
            buffer[offset + 6] = (byte)(streamId >> 16);
            buffer[offset + 7] = (byte)(streamId >> 8);
            buffer[offset + 8] = (byte)streamId;
        }

        private static void WriteUInt32(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)(value >> 24);
            buffer[offset + 1] = (byte)(value >> 16);
            buffer[offset + 2] = (byte)(value >> 8);
            buffer[offset + 3] = (byte)value;
        }

        /// <summary>读取一个完整 HTTP/2 帧（9 字节帧头 + 载荷），并校验帧长度合法性。</summary>
        public Http2Frame ReadFrame()
        {
            ReadExactInto(_frameHeader, 0, 9);
            int length = (_frameHeader[0] << 16) | (_frameHeader[1] << 8) | _frameHeader[2];
            int type = _frameHeader[3];
            int flags = _frameHeader[4];
            ValidateFrameHeader(length, type, flags);
            return new Http2Frame
            {
                Type = type,
                Flags = flags,
                StreamId = ((_frameHeader[5] & 0x7F) << 24) | (_frameHeader[6] << 16) | (_frameHeader[7] << 8) | _frameHeader[8],
                Payload = length > 0 ? ReadExact(length) : Array.Empty<byte>()
            };
        }

        /// <summary>校验帧长度上限与控制帧固定长度，防止异常帧导致越界或内存放大。</summary>
        /// <param name="length">帧头声明的载荷长度。</param>
        /// <param name="type">帧类型。</param>
        /// <param name="flags">帧标志。</param>
        internal static void ValidateFrameHeader(int length, int type, int flags)
        {
            if (length < 0 || length > DefaultMaxFrameSize)
                throw new IOException("HTTP/2 帧长度超过限制: " + length);
            ValidateControlFrameLength(length, type, flags);
        }

        /// <summary>按 RFC 7540 校验 RST_STREAM / SETTINGS / PING / GOAWAY 等控制帧的载荷长度。</summary>
        private static void ValidateControlFrameLength(int length, int type, int flags)
        {
            bool ack = (flags & 0x1) != 0;
            switch (type)
            {
                case 0x3: // RST_STREAM
                case 0x8: // WINDOW_UPDATE
                    if (length != 4)
                        throw new IOException("HTTP/2 控制帧长度无效: type=" + type + ", length=" + length);
                    break;
                case 0x4: // SETTINGS
                    if (ack ? length != 0 : length % 6 != 0)
                        throw new IOException("HTTP/2 SETTINGS 帧长度无效: " + length);
                    break;
                case 0x6: // PING
                    if (length != 8)
                        throw new IOException("HTTP/2 PING 帧长度无效: " + length);
                    break;
                case 0x7: // GOAWAY
                    if (length < 8)
                        throw new IOException("HTTP/2 GOAWAY 帧长度无效: " + length);
                    break;
            }
        }

        /// <summary>精确读取指定字节数；底层 ReadApplicationData 可能只返回部分数据，需要循环补齐。</summary>
        public byte[] ReadExact(int length)
        {
            var buffer = new byte[length];
            ReadExactInto(buffer, 0, length);
            return buffer;
        }

        private void ReadExactInto(byte[] buffer, int offset, int length)
        {
            int end = offset + length;
            while (offset < end)
            {
                int read = _protocol.ReadApplicationData(buffer, offset, end - offset);
                if (read <= 0)
                    throw new IOException("HTTP/2 连接提前关闭");
                offset += read;
            }
        }
    }
}
