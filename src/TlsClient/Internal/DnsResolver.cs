using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace TlsClient.Internal
{
    /// <summary>带超时控制的域名解析：直连与 SOCKS5 本地解析共用，避免 DNS 阻塞不受请求超时约束。</summary>
    internal static class DnsResolver
    {
        /// <summary>解析目标主机并优先返回 IPv4；IP 字面量直接返回，不触发 DNS 查询。</summary>
        /// <param name="host">目标主机名。</param>
        /// <param name="timeoutMilliseconds">解析超时毫秒数；0 表示不限制。</param>
        internal static IPAddress Resolve(string host, int timeoutMilliseconds)
        {
            IPAddress literal;
            if (IPAddress.TryParse(host, out literal))
                return literal;
            Task<IPAddress[]> task = Dns.GetHostAddressesAsync(host);
            IPAddress[] addresses = WaitForResult(task, timeoutMilliseconds, host);
            foreach (IPAddress address in addresses)
            {
                if (address.AddressFamily == AddressFamily.InterNetwork)
                    return address;
            }
            if (addresses.Length > 0)
                return addresses[0];
            throw new IOException("无法解析目标域名: " + host);
        }

        /// <summary>等待 DNS 任务并在超时时抛出 IOException，拆包 AggregateException。</summary>
        private static IPAddress[] WaitForResult(Task<IPAddress[]> task, int timeoutMilliseconds, string host)
        {
            try
            {
                if (timeoutMilliseconds > 0 && !task.Wait(timeoutMilliseconds))
                    throw new IOException("DNS 解析超时: " + host);
                return task.Result;
            }
            catch (AggregateException ex)
            {
                throw ex.InnerException ?? ex;
            }
        }
    }
}
