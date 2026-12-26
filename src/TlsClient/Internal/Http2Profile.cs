namespace TlsClient.Internal
{
    /// <summary>
    /// HTTP/2 指纹配置：SETTINGS 项及顺序、连接级 WINDOW_UPDATE 增量、伪头顺序。
    /// </summary>
    internal sealed class Http2Profile
    {
        public int[] SettingIds { get; }
        public int[] SettingValues { get; }
        public int ConnectionWindowIncrement { get; }
        public string[] PseudoHeaderOrder { get; }
        /// <summary>是否在 HEADERS 帧携带 Priority 标志与 5 字节优先级字段。</summary>
        public bool UsePriority { get; }

        private Http2Profile(int[] settingIds, int[] settingValues, int connectionWindowIncrement,
            string[] pseudoHeaderOrder, bool usePriority)
        {
            SettingIds = settingIds;
            SettingValues = settingValues;
            ConnectionWindowIncrement = connectionWindowIncrement;
            PseudoHeaderOrder = pseudoHeaderOrder;
            UsePriority = usePriority;
        }

        /// <summary>Firefox 风格：SETTINGS 1/2/4/5，伪头顺序 m,p,a,s。</summary>
        public static readonly Http2Profile Firefox = new Http2Profile(
            new[] { 1, 2, 4, 5 },
            new[] { 65536, 0, 131072, 16384 },
            12517377,
            new[] { ":method", ":path", ":authority", ":scheme" },
            false);

        /// <summary>Chrome 风格：SETTINGS 1/2/4/6，伪头顺序 m,a,s,p。</summary>
        public static readonly Http2Profile Chrome = new Http2Profile(
            new[] { 1, 2, 4, 6 },
            new[] { 65536, 0, 6291456, 262144 },
            15663105,
            new[] { ":method", ":authority", ":scheme", ":path" },
            true);

        /// <summary>Safari 风格：SETTINGS 4/3，伪头顺序 m,s,p,a。</summary>
        public static readonly Http2Profile Safari = new Http2Profile(
            new[] { 4, 3 },
            new[] { 4194304, 100 },
            10485760,
            new[] { ":method", ":scheme", ":path", ":authority" },
            false);

        /// <summary>按浏览器配置返回对应的 HTTP/2 指纹。</summary>
        public static Http2Profile For(BrowserProfile profile)
        {
            switch (profile)
            {
                case BrowserProfile.Firefox:
                    return Firefox;
                case BrowserProfile.Chrome:
                    return Chrome;
                case BrowserProfile.Safari:
                    return Safari;
                default:
                    throw new System.NotSupportedException("该浏览器配置没有对应的 HTTP/2 指纹: " + profile);
            }
        }
    }
}
