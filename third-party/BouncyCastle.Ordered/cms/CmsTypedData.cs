using BouncyCastleOrdered.Asn1;

namespace BouncyCastleOrdered.Cms
{
    public interface CmsTypedData
        : CmsProcessable
    {
        DerObjectIdentifier ContentType { get; }
    }
}
