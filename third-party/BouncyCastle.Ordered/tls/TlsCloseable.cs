using System;
using System.IO;

namespace BouncyCastleOrdered.Tls
{
    public interface TlsCloseable
    {
        /// <exception cref="IOException"/>
        void Close();
    }
}
