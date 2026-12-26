using System;

using BouncyCastleOrdered.Tls.Crypto;

namespace BouncyCastleOrdered.Tls
{
    public interface TlsPsk
    {
        byte[] Identity { get; }

        TlsSecret Key { get; }

        int PrfAlgorithm { get; }
    }
}
