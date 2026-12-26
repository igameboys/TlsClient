using System;

using BouncyCastleOrdered.Asn1.X509;
using BouncyCastleOrdered.Crypto;

namespace BouncyCastleOrdered.Crmf
{
    public interface IPKMacPrimitivesProvider   
    {
	    IDigest CreateDigest(AlgorithmIdentifier digestAlg);

        IMac CreateMac(AlgorithmIdentifier macAlg);
    }
}
