using System;
using System.IO;

namespace TlsClient.Proxy
{
    /// <summary>
    /// 前置缓冲只读流：先输出已读入内存的字节，再转发到底层流。
    /// 业务规则：HTTP 代理 CONNECT 响应头之后可能已有字节到达，必须原样留给后续 TLS 握手，不能丢弃。
    /// </summary>
    internal sealed class BufferedPrefixStream : Stream
    {
        private readonly byte[] _prefix;
        private readonly Stream _inner;
        private int _offset;

        /// <summary>用前置字节与底层流构造只读包装流。</summary>
        /// <param name="prefix">已从底层流读取、应优先返回的多余字节。</param>
        /// <param name="inner">底层流；本流释放时会一并释放它。</param>
        public BufferedPrefixStream(byte[] prefix, Stream inner)
        {
            _prefix = prefix ?? throw new ArgumentNullException(nameof(prefix));
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        /// <summary>优先读取前置缓冲，缓冲耗尽后转交底层流。</summary>
        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_offset < _prefix.Length)
            {
                int toCopy = Math.Min(count, _prefix.Length - _offset);
                Buffer.BlockCopy(_prefix, _offset, buffer, offset, toCopy);
                _offset += toCopy;
                return toCopy;
            }
            return _inner.Read(buffer, offset, count);
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        /// <summary>释放时同时关闭底层流，保证调用方只需释放包装流。</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _inner.Dispose();
            base.Dispose(disposing);
        }
    }
}
