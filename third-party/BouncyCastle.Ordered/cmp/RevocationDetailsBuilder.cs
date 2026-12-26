using System;

using BouncyCastleOrdered.Asn1;
using BouncyCastleOrdered.Asn1.Cmp;
using BouncyCastleOrdered.Asn1.Crmf;
using BouncyCastleOrdered.Asn1.X509;
using BouncyCastleOrdered.Crypto;
using BouncyCastleOrdered.Math;
using BouncyCastleOrdered.X509;

namespace BouncyCastleOrdered.Cmp
{
    public sealed class RevocationDetailsBuilder
    {
        private readonly CertTemplateBuilder m_templateBuilder = new CertTemplateBuilder();

        public RevocationDetailsBuilder SetPublicKey(AsymmetricKeyParameter publicKey) =>
            SetSubjectPublicKeyInfo(SubjectPublicKeyInfoFactory.CreateSubjectPublicKeyInfo(publicKey));

        [Obsolete("Use 'SetSubjectPublicKeyInfo' instead")]
        public RevocationDetailsBuilder SetPublicKey(SubjectPublicKeyInfo publicKey) =>
            SetSubjectPublicKeyInfo(spki: publicKey);

        public RevocationDetailsBuilder SetSubjectPublicKeyInfo(SubjectPublicKeyInfo spki)
        {
            if (spki != null)
            {
                m_templateBuilder.SetSubjectPublicKeyInfo(spki);
            }

            return this;
        }

        public RevocationDetailsBuilder SetIssuer(X509Name issuer)
        {
            if (issuer != null)
            {
                m_templateBuilder.SetIssuer(issuer);
            }

            return this;
        }

        public RevocationDetailsBuilder SetSerialNumber(BigInteger serialNumber)
        {
            if (serialNumber != null)
            {
                m_templateBuilder.SetSerialNumber(new DerInteger(serialNumber));
            }

            return this;
        }

        public RevocationDetailsBuilder SetSubject(X509Name subject)
        {
            if (subject != null)
            {
                m_templateBuilder.SetSubject(subject);
            }

            return this;
        }

        public RevocationDetails Build()
        {
            return new RevocationDetails(new RevDetails(m_templateBuilder.Build()));
        }
    }
}