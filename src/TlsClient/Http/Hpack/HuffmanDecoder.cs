using System.IO;
using System.Text;

namespace TlsClient.Http.Hpack
{
    /// <summary>
    /// HPACK Huffman 解码器：静态建树后逐位匹配，最多 257 个叶子节点。
    /// </summary>
    internal static class HuffmanDecoder
    {
        private const int EosSymbol = 256;
        private const int EosCode = 0x3fffffff;
        private const int EosCodeBits = 30;

        private sealed class Node
        {
            public int Symbol = -1;
            public Node Left;
            public Node Right;
        }

        private static readonly Node Root = BuildTree();

        /// <summary>将 Huffman 编码字节流解码为 UTF-8 字符串，并校验尾部 padding。</summary>
        public static string Decode(byte[] data)
        {
            byte[] output = new byte[data.Length * 2 + 1];
            int count = 0;
            int bitIndex = 0;
            int lastSymbolEnd = 0;
            Node node = Root;

            for (int i = 0; i < data.Length; i++)
            {
                byte value = data[i];
                for (int bit = 7; bit >= 0; bit--, bitIndex++)
                {
                    node = ((value >> bit) & 1) == 0 ? node.Left : node.Right;
                    if (node == null)
                        throw new IOException("HPACK Huffman 解码失败");
                    if (node.Symbol >= 0)
                    {
                        if (node.Symbol == EosSymbol)
                            throw new IOException("HPACK Huffman 遇到 EOS");
                        output[count++] = (byte)node.Symbol;
                        lastSymbolEnd = bitIndex + 1;
                        node = Root;
                    }
                }
            }

            int paddingBits = bitIndex - lastSymbolEnd;
            if (paddingBits >= 8 || !AreTrailingBitsSet(data, lastSymbolEnd))
                throw new IOException("HPACK Huffman padding 非法");
            return Encoding.UTF8.GetString(output, 0, count);
        }

        private static bool AreTrailingBitsSet(byte[] data, int startBit)
        {
            for (int i = startBit; i < data.Length * 8; i++)
            {
                if (((data[i >> 3] >> (7 - (i & 7))) & 1) == 0)
                    return false;
            }
            return true;
        }

        private static Node BuildTree()
        {
            var root = new Node();
            for (int symbol = 0; symbol < 256; symbol++)
                Insert(root, symbol, HuffmanTable.Codes[symbol], HuffmanTable.CodeLengths[symbol]);
            Insert(root, EosSymbol, EosCode, EosCodeBits);
            return root;
        }

        private static void Insert(Node root, int symbol, int code, int bits)
        {
            Node node = root;
            for (int i = bits - 1; i >= 0; i--)
            {
                bool isOne = ((code >> i) & 1) != 0;
                if (isOne)
                    node = node.Right ?? (node.Right = new Node());
                else
                    node = node.Left ?? (node.Left = new Node());
            }
            node.Symbol = symbol;
        }
    }
}
