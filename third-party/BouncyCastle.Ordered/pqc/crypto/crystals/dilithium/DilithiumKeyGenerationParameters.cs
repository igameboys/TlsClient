using System;

using BouncyCastleOrdered.Crypto;
using BouncyCastleOrdered.Security;

namespace BouncyCastleOrdered.Pqc.Crypto.Crystals.Dilithium
{
    [Obsolete("Use ML-DSA instead")]
    public class DilithiumKeyGenerationParameters
        : KeyGenerationParameters
    {
        private DilithiumParameters parameters;

        public DilithiumKeyGenerationParameters(SecureRandom random, DilithiumParameters parameters) : base(random, 255)
        {
            this.parameters = parameters;
        }

        public DilithiumParameters Parameters => parameters;
    }
}