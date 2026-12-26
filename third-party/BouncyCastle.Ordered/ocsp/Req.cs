using System;

using BouncyCastleOrdered.Asn1.Ocsp;
using BouncyCastleOrdered.Asn1.X509;
using BouncyCastleOrdered.X509;

namespace BouncyCastleOrdered.Ocsp
{
    public class Req
        : X509ExtensionBase
    {
        private readonly Request m_req;

        public Req(Request req)
        {
            m_req = req ?? throw new ArgumentNullException(nameof(req));
        }

        public CertificateID GetCertID() => new CertificateID(m_req.ReqCert);

        public X509Extensions SingleRequestExtensions => m_req.SingleRequestExtensions;

        protected override X509Extensions GetX509Extensions() => SingleRequestExtensions;
    }
}
