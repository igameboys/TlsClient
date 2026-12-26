using System.IO;

namespace BouncyCastleOrdered.Cms
{
    public interface CmsReadable
    {
        Stream GetInputStream();
    }
}
