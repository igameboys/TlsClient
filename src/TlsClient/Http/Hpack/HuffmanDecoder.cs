using System.Collections.Generic;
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

        /// <summary>将 Huffman 编码字节流解码为 UTF-8 字符串。</summary>
        public static string Decode(byte[] data)
        {
            var output = new List<byte>(data.Length * 2);
            Node node = Root;
            for (int i = 0; i < data.Length; i++)
                DecodeByte(data[i], ref node, output);
            return Encoding.UTF8.GetString(output.ToArray());
        }

        private static void DecodeByte(byte value, ref Node node, List<byte> output)
        {
            for (int bit = 7; bit >= 0; bit--)
            {
                node = ((value >> bit) & 1) == 0 ? node.Left : node.Right;
                if (node == null)
                    throw new IOException("HPACK Huffman 解码失败");
                TryEmitSymbol(ref node, output);
            }
        }

        private static void TryEmitSymbol(ref Node node, List<byte> output)
        {
            if (node.Symbol < 0)
                return;
            if (node.Symbol == EosSymbol)
                throw new IOException("HPACK Huffman 遇到 EOS");
            output.Add((byte)node.Symbol);
            node = Root;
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
