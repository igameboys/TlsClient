using BouncyCastleOrdered.Security;

namespace BouncyCastleOrdered.Crypto
{
    public static class CryptoServicesRegistrar
    {
        public static SecureRandom GetSecureRandom()
        {
            return new SecureRandom();
        }

        public static SecureRandom GetSecureRandom(SecureRandom secureRandom)
        {
            return secureRandom ?? GetSecureRandom();
        }
    }
}
