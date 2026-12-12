using HarmonyLib;

namespace SRMultiplayer.Patches
{
    /// <summary>
    /// Only the game that may simulate a slime or chicken (its owner, or the host while nobody owns it)
    /// picks and runs its behaviours, as it already does for drones. Every other game plays back what
    /// the owner syncs, so a boom slime explodes once, on the owner's timer. A game that has just lost
    /// ownership ends the behaviour it was in, so a hunter doesn't stay cloaked. The plexer still runs
    /// with its behaviours blocked, because its ground check also feeds KeepPuddleUpright and the chicken
    /// animation.
    /// </summary>
    [HarmonyPatch(typeof(SlimeSubbehaviourPlexer), "RegistryFixedUpdate")]
    class SlimeSubbehaviourPlexer_RegistryFixedUpdate
    {
        static void Prefix(SlimeSubbehaviourPlexer __instance, out bool __state)
        {
            __state = !SlimeEatAuthority.MaySimulate(__instance);
            if (!__state) return;
            if (__instance.currBehavior != null) __instance.ForceRethink();
            __instance.behaviorBlockers++;
        }

        static void Finalizer(SlimeSubbehaviourPlexer __instance, bool __state)
        {
            if (__state) __instance.behaviorBlockers--;
        }
    }
}
