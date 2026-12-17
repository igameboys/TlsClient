using Org.BouncyCastle.Tls;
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
    /// 对 BouncyCastle TLS 连接的读写封装：写整块应用数据，按长度读取帧头与载荷。
    /// </summary>
    internal sealed class Http2Connection
    {
        private readonly TlsClientProtocol _protocol;

        public Http2Connection(TlsClientProtocol protocol)
        {
            _protocol = protocol;
        }

        /// <summary>写出一段应用数据并立即 flush。</summary>
        public void Write(byte[] data)
        {
            _protocol.WriteApplicationData(data, 0, data.Length);
            _protocol.Flush();
        }

        /// <summary>读取一个完整 HTTP/2 帧（9 字节帧头 + 载荷）。</summary>
        public Http2Frame ReadFrame()
        {
            byte[] header = ReadExact(9);
            int length = (header[0] << 16) | (header[1] << 8) | header[2];
            var frame = new Http2Frame
            {
                Type = header[3],
                Flags = header[4],
                StreamId = ((header[5] & 0x7F) << 24) | (header[6] << 16) | (header[7] << 8) | header[8]
            };
            frame.Payload = length > 0 ? ReadExact(length) : Array.Empty<byte>();
            return frame;
        }

        /// <summary>精确读取指定字节数；底层 ReadApplicationData 可能只返回部分数据，需要循环补齐。</summary>
        public byte[] ReadExact(int length)
        {
            var buffer = new byte[length];
            int offset = 0;
            while (offset < length)
            {
                int read = _protocol.ReadApplicationData(buffer, offset, length - offset);
                if (read <= 0)
                    throw new IOException("HTTP/2 连接提前关闭");
                offset += read;
            }
            return buffer;
        }
    }
}
