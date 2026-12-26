using BouncyCastleOrdered.Tls;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TlsClient.Http.Hpack;
using TlsClient.Internal;

namespace TlsClient.Http
{
    /// <summary>
    /// 极简 HTTP/2 客户端：在 BouncyCastle TLS 连接上发送单个 GET 请求。
    /// SETTINGS、WINDOW_UPDATE、伪头顺序按 <see cref="Http2Profile"/> 区分 Firefox / Chrome / Safari 指纹。
    /// </summary>
    internal static class Http2Client
    {
        private static readonly byte[] ConnectionPrefaceBytes = Encoding.ASCII.GetBytes("PRI * HTTP/2.0\r\n\r\nSM\r\n\r\n");
        private static readonly byte[] FirefoxSettingsPayload = BuildSettingsPayload(Http2Profile.Firefox);
        private static readonly byte[] ChromeSettingsPayload = BuildSettingsPayload(Http2Profile.Chrome);
        private static readonly byte[] SafariSettingsPayload = BuildSettingsPayload(Http2Profile.Safari);
        private const int StreamId = 1;
        private const int FrameData = 0x0;
        private const int FrameHeaders = 0x1;
        private const int FrameRstStream = 0x3;
        private const int FrameSettings = 0x4;
        private const int FramePing = 0x6;
        private const int FrameGoAway = 0x7;
        private const int FrameContinuation = 0x9;
        private const int FlagEndStream = 0x1;
        private const int FlagEndHeaders = 0x4;
        private const int FlagPadded = 0x8;
        private const int FlagPriority = 0x20;

        /// <summary>在已握手的 TLS 连接上发送一个 HTTP/2 GET 请求并读取完整响应。</summary>
        public static HttpResponse Send(TlsClientProtocol protocol, Uri uri, IReadOnlyList<KeyValuePair<string, string>> headers, BrowserProfile browserProfile)
        {
            Http2Profile profile = Http2Profile.For(browserProfile);
            var connection = new Http2Connection(protocol);
            WriteRequest(connection, uri, headers, profile);
            var state = new Http2ResponseState();
            while (!state.EndStream)
                ProcessFrame(connection, connection.ReadFrame(), state);
            IReadOnlyList<string> setCookieHeaders = state.SetCookieHeaders.Count > 0 ? state.SetCookieHeaders : null;
            return HttpResponseReader.CreateResponse(
                state.StatusCode, GetReasonPhrase(state.StatusCode), state.Headers,
                state.Body.GetBuffer(), (int)state.Body.Length, setCookieHeaders);
        }

        /// <summary>合并写出前言、SETTINGS、连接级 WINDOW_UPDATE 和 HEADERS 帧。</summary>
        private static void WriteRequest(Http2Connection connection, Uri uri, IReadOnlyList<KeyValuePair<string, string>> headers, Http2Profile profile)
        {
            using (var stream = new MemoryStream())
            {
                AppendBytes(stream, ConnectionPrefaceBytes);
                AppendFrame(stream, FrameSettings, 0, 0, GetSettingsPayload(profile));
                AppendFrame(stream, 0x8, 0, 0, BuildUInt32Payload(profile.ConnectionWindowIncrement));
                byte[] headerBlock = HpackEncoder.EncodeRequest(uri, headers, profile.PseudoHeaderOrder);
                int headersFlags = FlagEndHeaders | FlagEndStream;
                if (profile.UsePriority)
                {
                    // Chromium 的 HEADERS 帧携带 Priority 标志与 5 字节优先级字段
                    headerBlock = BuildPriorityHeaderBlock(headerBlock);
                    headersFlags |= FlagPriority;
                }
                AppendFrame(stream, FrameHeaders, headersFlags, StreamId, headerBlock);
                connection.Write(stream.ToArray());
            }
        }

        /// <summary>在头块前加入 RFC 7540 §6.2 的 5 字节优先级字段：独占、依赖流 0、权重 256。</summary>
        internal static byte[] BuildPriorityHeaderBlock(byte[] hpackBlock)
        {
            var payload = new byte[5 + hpackBlock.Length];
            payload[0] = 0x80; // exclusive=1 且 stream_dependency 高字节为 0
            payload[4] = 0xFF; // weight=256（编码值 weight-1）
            Buffer.BlockCopy(hpackBlock, 0, payload, 5, hpackBlock.Length);
            return payload;
        }

        private static byte[] GetSettingsPayload(Http2Profile profile)
        {
            if (ReferenceEquals(profile, Http2Profile.Firefox))
                return FirefoxSettingsPayload;
            if (ReferenceEquals(profile, Http2Profile.Chrome))
                return ChromeSettingsPayload;
            if (ReferenceEquals(profile, Http2Profile.Safari))
                return SafariSettingsPayload;
            return BuildSettingsPayload(profile);
        }

        /// <summary>按帧类型分发处理。</summary>
        internal static void ProcessFrame(Http2Connection connection, Http2Frame frame, Http2ResponseState state)
        {
            switch (frame.Type)
            {
                case FrameData:
                    ProcessData(connection, frame, state);
                    break;
                case FrameHeaders:
                    ProcessHeaders(frame, state);
                    break;
                case FrameContinuation:
                    ProcessContinuation(frame, state);
                    break;
                case FrameSettings:
                    ProcessSettings(connection, frame);
                    break;
                case FramePing:
                    ProcessPing(connection, frame);
                    break;
                case FrameGoAway:
                    // 业务规则：流尚未结束就收到 GOAWAY 说明响应被服务端中断，不能当作完整响应返回
                    throw new IOException("HTTP/2 连接被服务端 GOAWAY 终止");
                case FrameRstStream:
                    if (frame.StreamId == StreamId)
                        throw new IOException("HTTP/2 RST_STREAM received");
                    break;
            }
        }

        /// <summary>处理 DATA 帧：剥离 padding 后追加响应体，并按整帧载荷长度补发 WINDOW_UPDATE。</summary>
        internal static void ProcessData(Http2Connection connection, Http2Frame frame, Http2ResponseState state)
        {
            if (frame.StreamId != StreamId)
                return;
            int offset = 0;
            int length = frame.Payload.Length;
            if ((frame.Flags & FlagPadded) != 0)
                ApplyPadding(frame.Payload, ref offset, ref length);
            if (length > 0)
                state.Body.Write(frame.Payload, offset, length);
            if ((frame.Flags & FlagEndStream) == 0)
            {
                // RFC 7540 §6.9.1：流量控制按整个 DATA 帧载荷（含 padding）扣减，窗口更新也必须按整帧长度计算
                SendWindowUpdate(connection, frame.Payload.Length);
            }
            else
            {
                state.EndStream = true;
            }
        }

        /// <summary>处理 HEADERS 帧：去掉 padding / priority 后收集头块。</summary>
        internal static void ProcessHeaders(Http2Frame frame, Http2ResponseState state)
        {
            if (frame.StreamId != StreamId)
                return;
            int offset = 0;
            int length = frame.Payload.Length;
            if ((frame.Flags & FlagPadded) != 0)
                ApplyPadding(frame.Payload, ref offset, ref length);
            if ((frame.Flags & FlagPriority) != 0)
            {
                if (length < 5)
                    throw new IOException("HTTP/2 HEADERS 帧 priority 字段不完整");
                offset += 5;
                length -= 5;
            }
            state.StartHeaderBlock(frame.Payload, offset, length);
            if ((frame.Flags & FlagEndHeaders) != 0)
                state.CompleteHeaderBlock();
            if ((frame.Flags & FlagEndStream) != 0)
                state.EndStream = true;
        }

        /// <summary>校验并剥离帧首部的 padding：首字节表示 padding 长度，业务规则要求不得越出载荷。</summary>
        /// <param name="payload">帧载荷。</param>
        /// <param name="offset">起始偏移，方法会跳过 pad-length 字节。</param>
        /// <param name="length">可用载荷长度，方法会扣除 pad-length 与 padding。</param>
        private static void ApplyPadding(byte[] payload, ref int offset, ref int length)
        {
            if (length < 1)
                throw new IOException("HTTP/2 帧 padding 长度字段缺失");
            int padLength = payload[offset];
            offset += 1;
            if (padLength > length - 1)
                throw new IOException("HTTP/2 帧 padding 越界");
            length -= 1 + padLength;
        }

        /// <summary>处理 CONTINUATION 帧：头块跨帧时继续追加。</summary>
        private static void ProcessContinuation(Http2Frame frame, Http2ResponseState state)
        {
            if (frame.StreamId != StreamId)
                return;
            state.AppendHeaderBlock(frame.Payload);
            if ((frame.Flags & FlagEndHeaders) != 0)
                state.CompleteHeaderBlock();
        }

        /// <summary>收到非 ACK 的 SETTINGS 帧时回复 ACK。</summary>
        private static void ProcessSettings(Http2Connection connection, Http2Frame frame)
        {
            if ((frame.Flags & 0x1) == 0)
                connection.WriteSettingsAck();
        }

        /// <summary>收到非 ACK 的 PING 帧时原样回复 ACK。</summary>
        private static void ProcessPing(Http2Connection connection, Http2Frame frame)
        {
            if ((frame.Flags & 0x1) == 0 && frame.Payload.Length == 8)
                connection.WritePingAck(frame.Payload);
        }

        /// <summary>按 <see cref="Http2Profile"/> 构造 SETTINGS 载荷。</summary>
        private static byte[] BuildSettingsPayload(Http2Profile profile)
        {
            using (var stream = new MemoryStream())
            {
                for (int i = 0; i < profile.SettingIds.Length; i++)
                    AppendSetting(stream, profile.SettingIds[i], profile.SettingValues[i]);
                return stream.ToArray();
            }
        }

        private static void AppendSetting(Stream stream, int id, int value)
        {
            stream.WriteByte((byte)(id >> 8));
            stream.WriteByte((byte)id);
            stream.WriteByte((byte)(value >> 24));
            stream.WriteByte((byte)(value >> 16));
            stream.WriteByte((byte)(value >> 8));
            stream.WriteByte((byte)value);
        }

        private static byte[] BuildUInt32Payload(int value)
        {
            return new[]
            {
                (byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value
            };
        }

        private static void SendWindowUpdate(Http2Connection connection, int increment)
        {
            if (increment <= 0)
                return;
            connection.WriteWindowUpdate(increment);
        }

        /// <summary>按 HTTP/2 帧格式写入 9 字节帧头 + 载荷。</summary>
        private static void AppendFrame(Stream stream, int frameType, int flags, int streamId, byte[] payload)
        {
            int length = payload?.Length ?? 0;
            stream.WriteByte((byte)((length >> 16) & 0xFF));
            stream.WriteByte((byte)((length >> 8) & 0xFF));
            stream.WriteByte((byte)(length & 0xFF));
            stream.WriteByte((byte)frameType);
            stream.WriteByte((byte)flags);
            stream.WriteByte((byte)((streamId >> 24) & 0x7F));
            stream.WriteByte((byte)((streamId >> 16) & 0xFF));
            stream.WriteByte((byte)((streamId >> 8) & 0xFF));
            stream.WriteByte((byte)(streamId & 0xFF));
            if (length > 0)
                stream.Write(payload, 0, length);
        }

        private static void AppendBytes(Stream stream, byte[] data)
        {
            stream.Write(data, 0, data.Length);
        }

        /// <summary>HTTP/2 无 Reason-Phrase，按状态码补全常规短语。</summary>
        private static string GetReasonPhrase(int statusCode)
        {
            switch (statusCode)
            {
                case 200: return "OK";
                case 201: return "Created";
                case 204: return "No Content";
                case 206: return "Partial Content";
                case 301: return "Moved Permanently";
                case 302: return "Found";
                case 303: return "See Other";
                case 304: return "Not Modified";
                case 307: return "Temporary Redirect";
                case 308: return "Permanent Redirect";
                case 400: return "Bad Request";
                case 403: return "Forbidden";
                case 404: return "Not Found";
                case 429: return "Too Many Requests";
                case 500: return "Internal Server Error";
                case 502: return "Bad Gateway";
                case 503: return "Service Unavailable";
                default: return "";
            }
        }
    }
}
