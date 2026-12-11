using HarmonyLib;
using SRMultiplayer.Networking;
using UnityEngine;

namespace SRMultiplayer.Debugging
{
    /// <summary>
    /// Test-only tracing of the eat -> produce chain (active only when AutoTest is active).
    /// Rule being checked: across both peers, every eat leads to exactly one produce.
    /// </summary>
    public static class EatTrace
    {
        public static int Eats, Produces, Blocked;

        public static string Who(GameObject go)
        {
            var na = go != null ? go.GetComponent<NetworkActor>() : null;
            if (na == null) return "net?";
            return "#" + na.ID + (na.IsLocal ? "(mine)" : "(owner " + na.Owner + ")");
        }

        public static void Log(string msg) => SRMP.Log($"{msg}  [eats={Eats} produces={Produces} blocked={Blocked}]", "EATTRACE");
    }

    [HarmonyPatch(typeof(SlimeEat), "EatAndProduce")]
    [HarmonyPriority(Priority.First)]
    static class Trace_EatAndProduce
    {
        static void Prefix(SlimeEat __instance, GameObject target, bool immediateMode)
        {
            if (!AutoTest.Active || !Globals.IsMultiplayer) return;
            EatTrace.Eats++;
            EatTrace.Log($"EAT slime {EatTrace.Who(__instance.gameObject)} ate {Identifiable.GetId(target)} {EatTrace.Who(target)} immediate={immediateMode} handlingPacket={Globals.HandlePacket}");
        }
    }

    [HarmonyPatch(typeof(SlimeEat), "Produce")]
    [HarmonyPriority(Priority.First)]
    static class Trace_Produce
    {
        static void Prefix(SlimeEat __instance, int count)
        {
            if (!AutoTest.Active || !Globals.IsMultiplayer) return;
            var na = __instance.GetComponent<NetworkActor>();
            bool owed = Patches.SlimeEatAuthority.Pending.TryGetValue(__instance, out int p) && p > 0;
            bool runs = Globals.HandlePacket || na == null || na.IsLocal || owed;
            if (runs) EatTrace.Produces += count; else EatTrace.Blocked += count;
            EatTrace.Log($"PRODUCE slime {EatTrace.Who(__instance.gameObject)} count={count} {(runs ? (owed ? "RUNS (latched at eat)" : "RUNS") : "BLOCKED (not owner)")}");
        }
    }
}
