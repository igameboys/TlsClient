using System;
using System.Collections.Generic;

namespace TlsClient.Http.Hpack
{
    /// <summary>
    /// HPACK 静态表（RFC 7541 附录 A，共 61 项）。
    /// </summary>
    internal static class HpackStaticTable
    {
        /// <summary>静态表名称，与 Values 一一对应。</summary>
        public static readonly string[] Names =
        {
            ":authority", ":method", ":method", ":path", ":path", ":scheme", ":scheme",
            ":status", ":status", ":status", ":status", ":status", ":status", ":status",
            "accept-charset", "accept-encoding", "accept-language", "accept-ranges", "accept",
            "access-control-allow-origin", "age", "allow", "authorization", "cache-control",
            "content-disposition", "content-encoding", "content-language", "content-length",
            "content-location", "content-range", "content-type", "cookie", "date", "etag", "expect",
            "expires", "from", "host", "if-match", "if-modified-since", "if-none-match", "if-range",
            "if-unmodified-since", "last-modified", "link", "location", "max-forwards",
            "proxy-authenticate", "proxy-authorization", "range", "referer", "refresh", "retry-after",
            "server", "set-cookie", "strict-transport-security", "transfer-encoding", "user-agent",
            "vary", "via", "www-authenticate"
        };

        /// <summary>静态表值，与 Names 一一对应。</summary>
        public static readonly string[] Values =
        {
            "", "GET", "POST", "/", "/index.html", "http", "https",
            "200", "204", "206", "304", "400", "404", "500",
            "", "gzip, deflate", "", "", "",
            "", "", "", "", "",
            "", "", "", "",
            "", "", "", "", "", "", "",
            "", "", "", "", "", "", "",
            "", "", "", "", "",
            "", "", "", "", "", "",
            "", "", "", "", "",
            "", "", ""
        };

        private static readonly Dictionary<string, int> NameIndexMap = BuildNameIndexMap();

        /// <summary>
        /// 返回 1 起始的静态表项；索引越界时返回 false。
        /// </summary>
        public static bool TryGetEntry(int index, out string name, out string value)
        {
            if (index >= 1 && index <= Names.Length)
            {
                name = Names[index - 1];
                value = Values[index - 1];
                return true;
            }
            name = null;
            value = null;
            return false;
        }

        /// <summary>
        /// 查询普通头名称（非伪头）在静态表中的索引；不存在返回 0。
        /// </summary>
        public static int FindNameIndex(string name)
        {
            int index;
            return NameIndexMap.TryGetValue(name, out index) ? index : 0;
        }

        private static Dictionary<string, int> BuildNameIndexMap()
        {
            var map = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < Names.Length; i++)
            {
                string name = Names[i];
                if (!name.StartsWith(":") && !map.ContainsKey(name))
                    map[name] = i + 1;
            }
            return map;
        }
    }
}
