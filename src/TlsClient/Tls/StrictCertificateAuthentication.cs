using BouncyCastleOrdered.Asn1;
using BouncyCastleOrdered.Asn1.X509;
using BouncyCastleOrdered.Tls;
using BouncyCastleOrdered.Tls.Crypto;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using TlsCertificateRequest = BouncyCastleOrdered.Tls.CertificateRequest;
using X509Extension = System.Security.Cryptography.X509Certificates.X509Extension;

namespace TlsClient.Tls
{
    /// <summary>
    /// 严格 TLS 服务端证书校验：使用系统信任链验证证书链，并校验 SAN/CN 与主机名匹配。
    /// 业务规则：仅在显式启用证书校验时挂载；证书链或主机名任一失败即中断握手。
    /// </summary>
    internal sealed class StrictCertificateAuthentication : TlsAuthentication
    {
        private readonly string _host;

        public StrictCertificateAuthentication(string host)
        {
            _host = host;
        }

        /// <summary>校验证书链与主机名；不通过时抛 IOException 中断握手。</summary>
        public void NotifyServerCertificate(TlsServerCertificate serverCertificate)
        {
            if (serverCertificate == null || serverCertificate.Certificate == null || serverCertificate.Certificate.IsEmpty)
                throw new IOException("TLS 服务端未提供证书");

            X509Certificate2[] certificates = ToX509Certificates(serverCertificate.Certificate);
            try
            {
                ValidateChain(certificates);
                ValidateHostName(certificates[0], _host);
            }
            finally
            {
                foreach (X509Certificate2 certificate in certificates)
                    certificate.Dispose();
            }
        }

        /// <summary>客户端不提供双向认证凭据。</summary>
        public TlsCredentials GetClientCredentials(TlsCertificateRequest certificateRequest)
        {
            return null;
        }

        /// <summary>把 BouncyCastle 证书链逐张转换为 .NET X509Certificate2（DER 编码）。</summary>
        private static X509Certificate2[] ToX509Certificates(Certificate certificate)
        {
            TlsCertificate[] source = certificate.GetCertificateList();
            if (source == null || source.Length == 0)
                throw new IOException("TLS 证书链为空");
            var result = new X509Certificate2[source.Length];
            for (int i = 0; i < source.Length; i++)
                result[i] = new X509Certificate2(source[i].GetEncoded());
            return result;
        }

        /// <summary>基于系统受信任根证书校验证书链，并把服务端提供的中间证书加入额外存储。</summary>
        private static void ValidateChain(X509Certificate2[] certificates)
        {
            using (var chain = new X509Chain())
            {
                chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
                chain.ChainPolicy.VerificationFlags = X509VerificationFlags.NoFlag;
                for (int i = 1; i < certificates.Length; i++)
                    chain.ChainPolicy.ExtraStore.Add(certificates[i]);
                if (!chain.Build(certificates[0]))
                    throw new IOException("TLS 证书链校验失败: " + DescribeChainStatus(chain));
            }
        }

        private static string DescribeChainStatus(X509Chain chain)
        {
            var builder = new StringBuilder();
            foreach (X509ChainStatus status in chain.ChainStatus)
            {
                if (builder.Length > 0)
                    builder.Append("; ");
                builder.Append(status.Status).Append(": ").Append(status.StatusInformation.Trim());
            }
            return builder.ToString();
        }

        /// <summary>从叶证书提取 SAN 中的 dNSName/IPAddress；无 SAN 时回退到 CN。</summary>
        private static IList<string> GetSubjectNames(X509Certificate2 certificate)
        {
            var names = new List<string>();
            bool hasSan = false;
            foreach (X509Extension extension in certificate.Extensions)
            {
                if (extension.Oid == null || extension.Oid.Value != "2.5.29.17")
                    continue;
                hasSan = true;
                AppendGeneralNames(names, extension.RawData);
            }
            if (!hasSan)
            {
                string commonName = certificate.GetNameInfo(X509NameType.SimpleName, false);
                if (!string.IsNullOrEmpty(commonName))
                    names.Add(commonName);
            }
            return names;
        }

        /// <summary>解析 ASN.1 GeneralNames，仅采集 DNS 与 IP 名称。</summary>
        private static void AppendGeneralNames(List<string> names, byte[] rawData)
        {
            var generalNames = GeneralNames.GetInstance(Asn1Object.FromByteArray(rawData));
            foreach (GeneralName generalName in generalNames.GetNames())
            {
                if (generalName.TagNo == GeneralName.DnsName)
                    names.Add(DerIA5String.GetInstance(generalName.Name).GetString());
                else if (generalName.TagNo == GeneralName.IPAddress)
                    names.Add(ParseIpAddress(generalName.Name));
            }
        }

        private static string ParseIpAddress(Asn1Encodable encodable)
        {
            byte[] bytes = DerOctetString.GetInstance(encodable).GetOctets();
            return bytes.Length == 4 || bytes.Length == 16 ? new IPAddress(bytes).ToString() : "";
        }

        /// <summary>校验叶证书主机名是否匹配目标主机；仅允许最左侧单个 * 通配符匹配一个 DNS 标签。</summary>
        /// <param name="pattern">证书中的 DNS/IP 名称。</param>
        /// <param name="host">目标主机名。</param>
        internal static bool MatchesHost(string pattern, string host)
        {
            if (string.IsNullOrEmpty(pattern) || string.IsNullOrEmpty(host))
                return false;
            if (pattern.Equals(host, StringComparison.OrdinalIgnoreCase))
                return true;
            // 业务规则：IP 地址与通配符证书不匹配，且通配符后缀不得是 IP 段，防止 * 跨段误放行
            if (IPAddress.TryParse(host, out _) || !pattern.StartsWith("*.", StringComparison.Ordinal))
                return false;
            string suffix = pattern.Substring(1);
            if (IPAddress.TryParse(suffix.TrimStart('.'), out _))
                return false;
            int firstDot = host.IndexOf('.');
            return firstDot > 0 && host.Substring(firstDot).Equals(suffix, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>校验叶证书与目标主机名是否匹配。</summary>
        private static void ValidateHostName(X509Certificate2 certificate, string host)
        {
            foreach (string name in GetSubjectNames(certificate))
            {
                if (MatchesHost(name, host))
                    return;
            }
            throw new IOException("TLS 证书主机名不匹配: " + host);
        }
    }
}
