using BouncyCastleOrdered.Crypto;
using BouncyCastleOrdered.Security;

namespace BouncyCastleOrdered.Pqc.Crypto.Saber
{
    public sealed class SaberKeyGenerationParameters
        : KeyGenerationParameters
    {
        private SaberParameters parameters;

        public SaberKeyGenerationParameters(SecureRandom random, SaberParameters saberParameters)
            : base(random, 256)
        {
            this.parameters = saberParameters;
        }

        public SaberParameters Parameters => parameters;
    }
}
