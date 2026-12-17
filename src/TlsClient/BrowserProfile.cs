namespace TlsClient
{
    /// <summary>
    /// 浏览器 / 客户端配置类型，决定 TLS ClientHello 指纹、HTTP 版本与默认请求头行为。
    /// 支持 Curl、Firefox、Chrome、Safari。
    /// </summary>
    public enum BrowserProfile
    {
        /// <summary>
        /// 对齐 curl.exe（Windows Schannel）的 TLS 1.2 指纹，使用 HTTP/1.1。
        /// </summary>
        Curl,

        /// <summary>
        /// 对齐 Firefox 146 的 TLS 1.3 指纹，使用 HTTP/2（h2）。
        /// </summary>
        Firefox,

        /// <summary>
        /// 对齐 Chrome 120 的 TLS 1.3 指纹，使用 Chrome HTTP/2 指纹（1/2/4/6 设置、伪头顺序 m,a,s,p）。
        /// </summary>
        Chrome,

        /// <summary>
        /// 对齐 Safari 16 的 TLS 1.3 指纹，使用 Safari HTTP/2 指纹（4/3 设置、伪头顺序 m,s,p,a）。
        /// </summary>
        Safari
    }
}
