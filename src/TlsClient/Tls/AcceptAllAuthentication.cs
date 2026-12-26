using BouncyCastleOrdered.Tls;

namespace TlsClient.Tls
{
    /// <summary>
    /// 不做证书校验的 TLS 认证回调（客户端只请求公开站点数据，沿用原项目做法）。
    /// 如需严格校验证书，可在此实现证书链与域名校验。
    /// </summary>
    internal sealed class AcceptAllAuthentication : TlsAuthentication
    {
        public void NotifyServerCertificate(TlsServerCertificate serverCertificate)
        {
        }

        public TlsCredentials GetClientCredentials(CertificateRequest certificateRequest)
        {
            return null;
        }
    }
}
