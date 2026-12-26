using BouncyCastleOrdered.Asn1;
using BouncyCastleOrdered.Asn1.Ocsp;
using BouncyCastleOrdered.X509;
using BouncyCastleOrdered.X509.Extension;

namespace BouncyCastleOrdered.Ocsp
{
    public static class OcspUtilities
    {
        public static Asn1OctetString GetNonce(IX509Extension extension) =>
            extension.GetExtension(OcspObjectIdentifiers.PkixOcspNonce, Asn1OctetString.GetInstance);
    }
}
