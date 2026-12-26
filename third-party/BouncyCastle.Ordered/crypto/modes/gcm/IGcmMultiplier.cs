using System;

namespace BouncyCastleOrdered.Crypto.Modes.Gcm
{
	[Obsolete("Will be removed")]
	public interface IGcmMultiplier
	{
		void Init(byte[] H);
		void MultiplyH(byte[] x);
	}
}
