using Lidgren.Network;

namespace SRMultiplayer.Packets
{
    /// <summary>
    /// A guest's whole vacpack as JSON (a list of VacpackSlot): guest to host when it changes, host to guest on rejoin.
    /// </summary>
    [Packet(PacketType.PlayerVacpack)]
    public class PacketPlayerVacpack : Packet
    {
        public string Slots;

        public PacketPlayerVacpack() { }
        public PacketPlayerVacpack(NetIncomingMessage im) { Deserialize(im); }
    }
}
