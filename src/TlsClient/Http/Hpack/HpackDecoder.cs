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
            var result = new List<KeyValuePair<string, string>>();
            int position = 0;
            while (position < data.Length)
            {
                if (IsTableSizeUpdate(data, position))
                {
                    UpdateMaxSize(DecodeInteger(data, ref position, 5));
                    continue;
                }
                result.Add(DecodeField(data, ref position));
            }
            return result;
        }

        private static bool IsTableSizeUpdate(byte[] data, int position)
        {
            int firstByte = data[position];
            return (firstByte & 0x80) == 0 && (firstByte & 0x40) == 0 && (firstByte & 0x20) != 0;
        }

        private KeyValuePair<string, string> DecodeField(byte[] data, ref int position)
        {
            int firstByte = data[position];
            if ((firstByte & 0x80) != 0)
                return GetEntry(DecodeInteger(data, ref position, 7));

            bool isIncremental = (firstByte & 0x40) != 0;
            int nameIndex = DecodeInteger(data, ref position, isIncremental ? 6 : 4);
            string name = nameIndex == 0 ? DecodeString(data, ref position) : GetEntry(nameIndex).Key;
            string value = DecodeString(data, ref position);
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

        private static int DecodeInteger(byte[] data, ref int position, int prefixBits)
        {
            if (position >= data.Length)
                throw new IOException("HPACK 整数不完整");
            int mask = (1 << prefixBits) - 1;
            int value = data[position++] & mask;
            if (value < mask)
                return value;

            int shift = 0;
                while (true)
                {
                    if (position >= data.Length)
                        throw new IOException("HPACK 整数不完整");
                    byte currentByte = data[position++];
                    value += (currentByte & 0x7F) << shift;
                    if ((currentByte & 0x80) == 0)
                        return value;
                    shift += 7;
                    if (shift > 28)
                        throw new IOException("HPACK 整数过长");
                }
        }

        private static string DecodeString(byte[] data, ref int position)
        {
            if (position >= data.Length)
                throw new IOException("HPACK 字符串不完整");
            bool isHuffman = (data[position] & 0x80) != 0;
            int length = DecodeInteger(data, ref position, 7);
            if (length < 0 || position + length > data.Length)
                throw new IOException("HPACK 字符串长度越界");
            byte[] bytes = new byte[length];
            System.Buffer.BlockCopy(data, position, bytes, 0, length);
            position += length;
            return isHuffman ? HuffmanDecoder.Decode(bytes) : Encoding.UTF8.GetString(bytes);
        }
    }
}
