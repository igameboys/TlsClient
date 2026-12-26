using System;
using System.IO;

using BouncyCastleOrdered.Asn1;
using BouncyCastleOrdered.Asn1.Cms;

namespace BouncyCastleOrdered.Cms
{
    /// <summary>A class representing null or absent content.</summary>
    public sealed class CmsAbsentContent
        : CmsTypedData, CmsReadable
    {
        private readonly DerObjectIdentifier m_contentType;

        public CmsAbsentContent()
            : this(CmsObjectIdentifiers.Data)
        {
        }

        public CmsAbsentContent(DerObjectIdentifier contentType)
        {
            m_contentType = contentType ?? throw new ArgumentNullException(nameof(contentType));
        }

        public Stream GetInputStream() => null;

        public void Write(Stream outStream)
        {
            // do nothing
        }

        public DerObjectIdentifier ContentType => m_contentType;
    }
}
