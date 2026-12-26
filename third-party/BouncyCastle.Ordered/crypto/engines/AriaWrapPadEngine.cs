using System;

namespace BouncyCastleOrdered.Crypto.Engines
{
    public class AriaWrapPadEngine
        : Rfc5649WrapEngine
    {
        public AriaWrapPadEngine()
            : base(new AriaEngine())
        {
        }
    }
}
