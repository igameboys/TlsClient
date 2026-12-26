using BouncyCastleOrdered.Asn1;
using BouncyCastleOrdered.Crypto;
using BouncyCastleOrdered.Crypto.Operators;
using BouncyCastleOrdered.Security;

namespace BouncyCastleOrdered.Operators
{
    public class CmsContentEncryptorBuilder
    {
        private readonly SecureRandom m_random;
        private readonly DerObjectIdentifier m_encryptionOid;
        private readonly int m_keySize;

        public CmsContentEncryptorBuilder(DerObjectIdentifier encryptionOID)
            : this(random: null, encryptionOID)
        {
        }

        public CmsContentEncryptorBuilder(DerObjectIdentifier encryptionOID, int keySize)
            : this(random: null, encryptionOID, keySize)
        {
        }

        public CmsContentEncryptorBuilder(SecureRandom random, DerObjectIdentifier encryptionOid)
            : this(random, encryptionOid, -1)
        {
        }

        public CmsContentEncryptorBuilder(SecureRandom random, DerObjectIdentifier encryptionOid, int keySize)
        {
            m_random = random;
            m_encryptionOid = encryptionOid;
            m_keySize = keySize;
        }

        public ICipherBuilderWithKey Build() => new Asn1CipherBuilderWithKey(m_encryptionOid, m_keySize, m_random);
    }
}
