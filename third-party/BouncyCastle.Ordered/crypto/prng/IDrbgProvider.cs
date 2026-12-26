using System;

using BouncyCastleOrdered.Crypto.Prng.Drbg;

namespace BouncyCastleOrdered.Crypto.Prng
{
    internal interface IDrbgProvider
    {
        ISP80090Drbg Get(IEntropySource entropySource);
    }
}
