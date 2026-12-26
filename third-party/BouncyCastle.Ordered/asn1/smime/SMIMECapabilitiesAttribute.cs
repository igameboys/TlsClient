using BouncyCastleOrdered.Asn1.X509;

namespace BouncyCastleOrdered.Asn1.Smime
{
    public class SmimeCapabilitiesAttribute
        : AttributeX509
    {
        public SmimeCapabilitiesAttribute(SmimeCapabilityVector capabilities)
            : base(SmimeAttributes.SmimeCapabilities,
                DerSet.FromElement(DerSequence.FromVector(capabilities.ToAsn1EncodableVector())))
        {
        }
    }
}
