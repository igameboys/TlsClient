using System;
using System.IO;

using BouncyCastleOrdered.Asn1;
using BouncyCastleOrdered.Asn1.Cmp;
using BouncyCastleOrdered.Asn1.Pkcs;
using BouncyCastleOrdered.Cms;
using BouncyCastleOrdered.X509;

namespace BouncyCastleOrdered.Cmp
{
    /// <summary>Carrier class for a <see cref="CmpCertificate"/> over CMS.</summary>
    public sealed class CmsProcessableCmpCertificate
        : CmsTypedData
    {
        private readonly CmpCertificate m_cmpCertificate;

        public CmsProcessableCmpCertificate(X509Certificate certificate)
            : this(new CmpCertificate(certificate.CertificateStructure))
        {
        }

        public CmsProcessableCmpCertificate(CmpCertificate cmpCertificate)
        {
            m_cmpCertificate = cmpCertificate ?? throw new ArgumentNullException(nameof(cmpCertificate));
        }

        public void Write(Stream outStream)
        {
            m_cmpCertificate.EncodeTo(outStream);
        }

        public DerObjectIdentifier ContentType => PkcsObjectIdentifiers.Data;
    }
}
