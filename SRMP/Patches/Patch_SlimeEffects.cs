using HarmonyLib;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using System;
using System.Collections;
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

    /// <summary>The signal names the grabbed target, so every game draws the tentacle or vine to the same actor.</summary>
    [HarmonyPatch(typeof(TentacleGrapple), "MaybeGrapple")]
    class TentacleGrapple_MaybeGrapple
    {
        static void Postfix(TentacleGrapple __instance, GameObject target, bool __result) => SlimeEffects.SendGrab(__instance, target, __result);
    }

    /// <summary>The tangle slime reaches with a vine from the ground instead of a tentacle.</summary>
    [HarmonyPatch(typeof(GroundVine), "MaybeGrapple")]
    class GroundVine_MaybeGrapple
    {
        static void Postfix(GroundVine __instance, GameObject target, bool __result) => SlimeEffects.SendGrab(__instance, target, __result);
    }

    /// <summary>The tentacle retracts, which is what pulls, only in the game that simulates its target. The other games draw it.</summary>
    [HarmonyPatch(typeof(TentacleHook), "Init")]
    class TentacleHook_Init
    {
        static void Postfix(TentacleHook __instance, GameObject target)
        {
            if (!SlimeEffects.SimulatedHere(target.transform)) __instance.SetPauseRetract(true);
        }
    }

    [HarmonyPatch(typeof(DervishSlimeSpin), "Selected")]
    class DervishSlimeSpin_Selected
    {
        static void Postfix(DervishSlimeSpin __instance)
        {
            bool whirlwind = __instance.emotions.GetCurr(SlimeEmotions.Emotion.AGITATION) >= DervishSlimeSpin.WHIRLWIND_CUTOFF;
            SlimeMoods.Send(__instance, PacketActorFX.FXType.DervishSpin, whirlwind ? 2 : 1);
        }
    }

    [HarmonyPatch(typeof(DervishSlimeSpin), "Deselected")]
    class DervishSlimeSpin_Deselected
    {
        static void Postfix(DervishSlimeSpin __instance) => SlimeMoods.Send(__instance, PacketActorFX.FXType.DervishSpin, false);
    }

    /// <summary>A whirlwind exists in every game, and each one catches only the items its game simulates. A catch on a drawn copy would take the item's ownership.</summary>
    [HarmonyPatch(typeof(ActorVortexer), "Connect", typeof(GameObject))]
    class ActorVortexer_Connect
    {
        static bool Prefix(GameObject gameObject) => SlimeEffects.SimulatedHere(gameObject.transform);
    }

    /// <summary>
    /// The owner's launch puts spikes down in two steps: the big one where the slime stands, then a ring of small ones
    /// once the slime is in the air. Each step sends where the slime is and the seed of its random choices, and the
    /// other games place the same spikes there. Each game's own player takes damage from the spikes in its own game.
    /// </summary>
    [HarmonyPatch(typeof(CrystalSlimeLaunch), "CreateSpikes", new Type[0])]
    class CrystalSlimeLaunch_CreateSpikes
    {
        static void Postfix(CrystalSlimeLaunch __instance, ref IEnumerator __result)
        {
            if (Globals.IsMultiplayer && !Globals.HandlePacket) __result = SlimeEffects.ShareSpikes(__instance, __result);
        }
    }

    /// <summary>
    /// Every game runs the explosion, so each pushes only the actors it simulates: the owner's push reaches the
    /// other games as movement. A push on a drawn copy would only fight the owner's positions.
    /// </summary>
    [HarmonyPatch(typeof(PhysicsUtil), "SoftExplosionForce")]
    class PhysicsUtil_SoftExplosionForce
    {
        static bool Prefix(Rigidbody body) => SlimeEffects.SimulatedHere(body);
    }

    static class SlimeEffects
    {
        internal static void SendGrab(Component slime, GameObject target, bool grabbed)
        {
            var targetActor = target.GetComponent<NetworkActor>();
            if (grabbed && targetActor != null) SlimeMoods.Send(slime, PacketActorFX.FXType.TargetGrab, targetActor.ID);
        }

        internal static IEnumerator ShareSpikes(CrystalSlimeLaunch crystal, IEnumerator launch)
        {
            var step = PacketActorFX.FXType.CrystalSpikes;
            bool more = true;
            while (more)
            {
                int seed = Randoms.SHARED.GetInt();
                SlimeMoods.Send(crystal, step, seed, crystal.transform.position);
                step = PacketActorFX.FXType.CrystalSpikeRing;
                NetworkActorFX.WithSeed(seed, () => more = launch.MoveNext());
                if (more) yield return launch.Current;
            }
        }

        /// <summary>True when this game moves the actor: it owns it, or nobody does and this is the host. Things that aren't actors count as ours.</summary>
        internal static bool SimulatedHere(Component actor)
        {
            if (!Globals.IsMultiplayer) return true;
            var netActor = actor.GetComponentInParent<NetworkActor>();
            return netActor == null || netActor.IsLocal || (netActor.Owner == 0 && Globals.IsServer);
        }
    }
}
