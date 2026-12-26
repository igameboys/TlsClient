using System;

namespace BouncyCastleOrdered.Bcpg.OpenPgp
{
	public interface IStreamGenerator
	{
		[Obsolete("Dispose any opened Stream directly")]
		void Close();
	}
}
