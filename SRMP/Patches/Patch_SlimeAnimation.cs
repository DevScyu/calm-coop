using HarmonyLib;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using System;

namespace SRMultiplayer.Patches
{
    /// <summary>Sends every slime face reaction, from whichever game raised it, so the shooter's wince and the owner's alarm show everywhere.</summary>
    [HarmonyPatch(typeof(SlimeFaceAnimator), "SetTrigger")]
    class SlimeFaceAnimator_SetTrigger
    {
        static void Postfix(SlimeFaceAnimator __instance, string trigger)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket) return;

            int index = Array.IndexOf(NetworkActorFX.FaceTriggers, trigger);
            var netActor = __instance.GetComponent<NetworkActor>();
            if (index < 0 || netActor == null) return;

            new PacketActorFX()
            {
                ID = netActor.ID,
                Type = (byte)PacketActorFX.FXType.FaceTrigger,
                Count = index
            }.Send();
        }
    }

    /// <summary>Sends the bite flag. The other games set it directly: StartChomp needs a real target there.</summary>
    [HarmonyPatch(typeof(Chomper), "StartChomp")]
    class Chomper_StartChomp
    {
        static void Postfix(Chomper __instance, bool quick)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket) return;

            var netActor = __instance.GetComponent<NetworkActor>();
            if (netActor == null) return;

            new PacketActorFX()
            {
                ID = netActor.ID,
                Type = (byte)(quick ? PacketActorFX.FXType.SlimeQuickBite : PacketActorFX.FXType.SlimeBite)
            }.Send();
        }
    }
}
