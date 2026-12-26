using System;

using BouncyCastleOrdered.Asn1;
using BouncyCastleOrdered.Asn1.Ocsp;
using BouncyCastleOrdered.Asn1.X509;
using BouncyCastleOrdered.Crypto;
using BouncyCastleOrdered.Security;
using BouncyCastleOrdered.X509;

namespace BouncyCastleOrdered.Ocsp
{
    /// <summary>Carrier for a ResponderID.</summary>
    public class RespID
        : IEquatable<RespID>
    {
        private readonly ResponderID m_id;

        public RespID(ResponderID id)
        {
            m_id = id ?? throw new ArgumentNullException(nameof(id));
        }

        public RespID(X509Name name)
        {
            m_id = new ResponderID(name);
        }

        public RespID(AsymmetricKeyParameter publicKey)
        {
            try
            {
                SubjectPublicKeyInfo info = SubjectPublicKeyInfoFactory.CreateSubjectPublicKeyInfo(publicKey);
                byte[] key = info.PublicKey.GetBytes();
                byte[] keyHash = DigestUtilities.CalculateDigest("SHA1", key);

                m_id = new ResponderID(new DerOctetString(keyHash));
            }
            catch (Exception e)
            {
                throw new OcspException("problem creating ID", e);
            }
        }

        public ResponderID ToAsn1Object() => m_id;

        public bool Equals(RespID other) => this == other || m_id.Equals(other?.m_id);

        public override bool Equals(object obj) => Equals(obj as RespID);

        public override int GetHashCode() => m_id.GetHashCode();
    }
}
