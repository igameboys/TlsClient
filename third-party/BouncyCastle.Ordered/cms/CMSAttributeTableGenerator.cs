using System.Collections.Generic;

using BouncyCastleOrdered.Asn1.Cms;

namespace BouncyCastleOrdered.Cms
{
    /// <remarks>
    /// The 'Signature' parameter is only available when generating unsigned attributes.
    /// </remarks>
    public enum CmsAttributeTableParameter
    {
        ContentType, Digest, Signature, DigestAlgorithmIdentifier, SignatureAlgorithmIdentifier, MacAlgorithmIdentifier,
    }

    public interface CmsAttributeTableGenerator
    {
        AttributeTable GetAttributes(IDictionary<CmsAttributeTableParameter, object> parameters);
    }
}
