using System;

using BouncyCastleOrdered.Asn1;
using BouncyCastleOrdered.Asn1.X509;
using BouncyCastleOrdered.Crypto;

namespace BouncyCastleOrdered.X509.Extension
{
    /// <summary>A high level subject key identifier.</summary>
    [Obsolete("Use 'X509ExtensionUtilities' methods instead")]
    public class SubjectKeyIdentifierStructure
        : SubjectKeyIdentifier
    {
        public SubjectKeyIdentifierStructure(Asn1OctetString encodedValue)
            : base(Asn1OctetString.GetInstance(encodedValue.GetOctets()))
        {
        }

        public SubjectKeyIdentifierStructure(AsymmetricKeyParameter pubKey)
            : base(keyID: X509ExtensionUtilities.CalculateKeyIdentifier(pubKey))
        {
        }
    }
}
