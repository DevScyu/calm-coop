using HarmonyLib;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using UnityEngine;

namespace SRMultiplayer.Patches
{
    /// <summary>
    /// Boom explosions, rad auras and feral stomps are replayed effects: the game that simulates the slime sends the
    /// start, and every other game runs the game's own effect in <see cref="NetworkActorFX.Apply"/>.
    /// </summary>
    [HarmonyPatch(typeof(BoomSlimeExplode), "Selected")]
    class BoomSlimeExplode_Selected
    {
        static void Postfix(BoomSlimeExplode __instance) => SlimeMoods.Send(__instance, PacketActorFX.FXType.BoomStart, true);
    }

    [HarmonyPatch(typeof(RadSlimeExpand), "Selected")]
    class RadSlimeExpand_Selected
    {
        static void Postfix(RadSlimeExpand __instance) => SlimeMoods.Send(__instance, PacketActorFX.FXType.RadExpand, true);
    }

    [HarmonyPatch(typeof(FeralSlimeButtstomp), "StompingAction")]
    class FeralSlimeButtstomp_StompingAction
    {
        static void Postfix(FeralSlimeButtstomp __instance) => SlimeMoods.Send(__instance, PacketActorFX.FXType.Buttstomp, true);
    }

    /// <summary>
    /// Every game runs the explosion, so each pushes only the actors it simulates: the owner's push reaches the
    /// other games as movement. A push on a drawn copy would only fight the owner's positions.
    /// </summary>
    [HarmonyPatch(typeof(PhysicsUtil), "SoftExplosionForce")]
    class PhysicsUtil_SoftExplosionForce
    {
        static bool Prefix(Rigidbody body)
        {
            if (!Globals.IsMultiplayer) return true;
            var netActor = body.GetComponentInParent<NetworkActor>();
            return netActor == null || netActor.IsLocal || (netActor.Owner == 0 && Globals.IsServer);
        }
    }
}
