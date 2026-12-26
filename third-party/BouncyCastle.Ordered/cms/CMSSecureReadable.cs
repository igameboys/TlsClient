using System;

using BouncyCastleOrdered.Asn1.X509;
using BouncyCastleOrdered.Crypto.Parameters;

namespace BouncyCastleOrdered.Cms
{
	internal interface CmsSecureReadable
	{
		AlgorithmIdentifier Algorithm { get; }
		object CryptoObject { get; }
		CmsReadable GetReadable(KeyParameter key);
	}
}
