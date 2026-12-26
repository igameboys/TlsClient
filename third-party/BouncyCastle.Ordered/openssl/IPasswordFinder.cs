using System;

namespace BouncyCastleOrdered.OpenSsl
{
	public interface IPasswordFinder
	{
		char[] GetPassword();
	}
}
