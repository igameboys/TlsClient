using BouncyCastleOrdered.Crypto;
using BouncyCastleOrdered.Utilities;

namespace BouncyCastleOrdered.Pqc.Crypto.Lms
{
    public abstract class LmsKeyParameters
        : AsymmetricKeyParameter, IEncodable
    {
        internal LmsKeyParameters(bool isPrivateKey)
            : base(isPrivateKey)
        {
        }

        public abstract byte[] GetEncoded();
    }
}
