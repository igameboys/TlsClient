using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace TlsClient.Http.Hpack
{
    /// <summary>
    /// 响应侧 HPACK 解码器：支持静态表、动态表、动态表大小更新和 Huffman 字符串。
    /// </summary>
    internal sealed class HpackDecoder
    {
        private const int MaxAllowedTableSize = 65536;
        private readonly List<KeyValuePair<string, string>> _dynamic = new List<KeyValuePair<string, string>>();
        private int _maxSize = 4096;
        private int _currentSize;

        /// <summary>解码一个完整头块（可由 HEADERS + CONTINUATION 拼接而来）。</summary>
        public List<KeyValuePair<string, string>> Decode(byte[] data)
        {
            return Decode(data, data.Length);
        }

        /// <summary>解码头块的前 length 个字节，支持直接传入缓冲区的有效区段。</summary>
        public List<KeyValuePair<string, string>> Decode(byte[] data, int length)
        {
            var result = new List<KeyValuePair<string, string>>();
            int position = 0;
            while (position < length)
            {
                if (IsTableSizeUpdate(data[position]))
                {
                    UpdateMaxSize(DecodeInteger(data, ref position, length, 5));
                    continue;
                }
                result.Add(DecodeField(data, ref position, length));
            }
            return result;
        }

        private static bool IsTableSizeUpdate(int firstByte)
        {
            return (firstByte & 0x80) == 0 && (firstByte & 0x40) == 0 && (firstByte & 0x20) != 0;
        }

        private KeyValuePair<string, string> DecodeField(byte[] data, ref int position, int length)
        {
            int firstByte = data[position];
            if ((firstByte & 0x80) != 0)
                return GetEntry(DecodeInteger(data, ref position, length, 7));

            bool isIncremental = (firstByte & 0x40) != 0;
            int nameIndex = DecodeInteger(data, ref position, length, isIncremental ? 6 : 4);
            string name = nameIndex == 0 ? DecodeString(data, ref position, length) : GetEntry(nameIndex).Key;
            string value = DecodeString(data, ref position, length);
            if (isIncremental)
                AddDynamic(name, value);
            return new KeyValuePair<string, string>(name, value);
        }

        private void UpdateMaxSize(int newSize)
        {
            if (newSize > MaxAllowedTableSize)
                throw new IOException("HPACK 动态表大小超出限制");
            _maxSize = newSize;
            Evict();
        }

        private KeyValuePair<string, string> GetEntry(int index)
        {
            if (index < 1)
                throw new IOException("HPACK 索引非法");
            string name;
            string value;
            if (HpackStaticTable.TryGetEntry(index, out name, out value))
                return new KeyValuePair<string, string>(name, value);
            int dynamicIndex = index - HpackStaticTable.Names.Length - 1;
            if (dynamicIndex < 0 || dynamicIndex >= _dynamic.Count)
                throw new IOException("HPACK 动态表索引越界");
            return _dynamic[dynamicIndex];
        }

        private void AddDynamic(string name, string value)
        {
            int entrySize = EntrySize(name, value);
            if (entrySize > _maxSize)
            {
                _dynamic.Clear();
                _currentSize = 0;
                return;
            }
            while (_currentSize + entrySize > _maxSize && _dynamic.Count > 0)
                RemoveOldest();
            _dynamic.Insert(0, new KeyValuePair<string, string>(name, value));
            _currentSize += entrySize;
        }

        private void Evict()
        {
            while (_currentSize > _maxSize && _dynamic.Count > 0)
                RemoveOldest();
        }

        private void RemoveOldest()
        {
            int lastIndex = _dynamic.Count - 1;
            var entry = _dynamic[lastIndex];
            _dynamic.RemoveAt(lastIndex);
            _currentSize -= EntrySize(entry.Key, entry.Value);
        }

        private static int EntrySize(string name, string value)
        {
            return Encoding.UTF8.GetByteCount(name) + Encoding.UTF8.GetByteCount(value) + 32;
        }

        private static int DecodeInteger(byte[] data, ref int position, int length, int prefixBits)
        {
            if (position >= length)
                throw new IOException("HPACK 整数不完整");
            int mask = (1 << prefixBits) - 1;
            long value = data[position++] & mask;
            if (value < mask)
                return (int)value;

            int shift = 0;
            while (true)
            {
                if (shift > 28)
                    throw new IOException("HPACK 整数过长");
                if (position >= length)
                    throw new IOException("HPACK 整数不完整");
                byte currentByte = data[position++];
                value += (long)(currentByte & 0x7F) << shift;
                if (value > int.MaxValue)
                    throw new IOException("HPACK 整数过长");
                if ((currentByte & 0x80) == 0)
                    return (int)value;
                shift += 7;
            }
        }

        private static string DecodeString(byte[] data, ref int position, int length)
        {
            if (position >= length)
                throw new IOException("HPACK 字符串不完整");
            bool isHuffman = (data[position] & 0x80) != 0;
            int stringLength = DecodeInteger(data, ref position, length, 7);
            if (stringLength < 0 || position + stringLength > length)
                throw new IOException("HPACK 字符串长度越界");
            if (isHuffman)
            {
                byte[] bytes = new byte[stringLength];
                Buffer.BlockCopy(data, position, bytes, 0, stringLength);
                position += stringLength;
                return HuffmanDecoder.Decode(bytes);
            }
            string result = Encoding.UTF8.GetString(data, position, stringLength);
            position += stringLength;
            return result;
        }
    }
}
