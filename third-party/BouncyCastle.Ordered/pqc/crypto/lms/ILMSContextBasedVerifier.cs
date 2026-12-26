namespace BouncyCastleOrdered.Pqc.Crypto.Lms
{
    public interface ILmsContextBasedVerifier
    {
        LmsContext GenerateLmsContext(byte[] signature);

        bool Verify(LmsContext context);
    }
}