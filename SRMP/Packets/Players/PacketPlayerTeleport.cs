using Lidgren.Network;
using UnityEngine;

namespace SRMultiplayer.Packets
{
    /// <summary>
    /// Moves a player at once: ID is the player to move. Sent reliably to that player's game, or to the host to pass on.
    /// OnLoad is the host placing a guest where its save left it, which skips the teleport effect.
    /// </summary>
    [Packet(PacketType.PlayerTeleport)]
    public class PacketPlayerTeleport : Packet
    {
        public byte ID;
        public Vector3 Position;
        public float Rotation;
        public float WeaponY;
        public byte RegionSet;
        public bool OnLoad;

        public PacketPlayerTeleport() { }
        public PacketPlayerTeleport(NetIncomingMessage im) { Deserialize(im); }
    }
}
