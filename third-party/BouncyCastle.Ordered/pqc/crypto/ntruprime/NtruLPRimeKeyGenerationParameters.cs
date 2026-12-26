using BouncyCastleOrdered.Crypto;
using BouncyCastleOrdered.Security;

namespace BouncyCastleOrdered.Pqc.Crypto.NtruPrime
{
    public class NtruLPRimeKeyGenerationParameters : KeyGenerationParameters
    {
        private NtruLPRimeParameters _primeParameters;
        
        public NtruLPRimeKeyGenerationParameters(SecureRandom random, NtruLPRimeParameters ntruPrimeParameters) : base(random,256)
        {
            this._primeParameters = ntruPrimeParameters;
        }

        public NtruLPRimeParameters Parameters => _primeParameters;

    }
}
