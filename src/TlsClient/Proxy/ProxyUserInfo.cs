using System;

namespace TlsClient.Proxy
{
    /// <summary>
    /// 代理地址中 user:pass 用户信息的公共解析逻辑。
    /// </summary>
    internal static class ProxyUserInfo
    {
        /// <summary>解析 userInfo 字符串，按 URL 解码用户名与密码；无用户信息时返回空字符串。</summary>
        public static void Parse(string userInfo, out string userName, out string password)
        {
            userName = "";
            password = "";
            if (string.IsNullOrEmpty(userInfo))
                return;
            string[] parts = userInfo.Split(new[] { ':' }, 2);
            userName = Uri.UnescapeDataString(parts[0]);
            password = parts.Length > 1 ? Uri.UnescapeDataString(parts[1]) : "";
        }
    }
}
