using System.IO;

namespace BouncyCastleOrdered.Bcpg.OpenPgp
{
    public class PgpReserved
        : PgpObject
    {
        private readonly ReservedPacket m_packet;

        internal PgpReserved(BcpgInputStream bcpgInput)
        {
            Packet packet = bcpgInput.ReadPacket();
            if (!(packet is ReservedPacket reservedPacket))
                throw new IOException("unexpected packet in stream: " + packet);

            m_packet = reservedPacket;
        }
    }
}
