using Lidgren.Network;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace SRMultiplayer.Packets
{
    [Packet(PacketType.ActorFX)]
    public class PacketActorFX : Packet
    {
        public enum FXType
        {
            SlimeEatFX,
            SlimeEatFavoriteFX,
            SlimeTransformFX,
            SlimeProduceFX,
            FaceTrigger,
            SlimeBite,
            SlimeQuickBite,
            SeekingFood,
            Stealth,
            RockMode,
            ButtWiggle,
            BoomStart,
            RadExpand,
            Buttstomp,
            TargetGrab,
            DervishSpin,
            CrystalSpikes,
            CrystalSpikeRing
        }
        public int ID;
        public byte Type;
        public int Count;
        /// <summary>Where a placed effect happens, for the effects that depend on where the slime is.</summary>
        public Vector3 Position;

        public PacketActorFX() { }
        public PacketActorFX(NetIncomingMessage im) { Deserialize(im); }
    }
}
