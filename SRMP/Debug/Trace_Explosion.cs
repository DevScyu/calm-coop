using HarmonyLib;
using SRMultiplayer.Networking;
using UnityEngine;

namespace SRMultiplayer.Debugging
{
    /// <summary>Test-only tracing of explosions and the pushes they give actors (active only when AutoTest is active).</summary>
    [HarmonyPatch(typeof(PhysicsUtil), "Explode")]
    [HarmonyPriority(Priority.First)]
    static class Trace_Explode
    {
        static void Prefix(GameObject source)
        {
            if (!AutoTest.Active) return;
            var p = source.transform.position;
            var na = source.GetComponent<NetworkActor>();
            SRMP.Log($"explode by {source.name} #{na?.ID} at ({p.x:0.00} {p.y:0.00} {p.z:0.00}) t={Time.time:0.00}", "EXPLOSION");
            foreach (var near in Physics.OverlapSphere(p, 7f))
            {
                var nearActor = near.GetComponentInParent<NetworkActor>();
                if (nearActor != null && !near.isTrigger && near.attachedRigidbody != null && nearActor.gameObject != source) SRMP.Log($"in range {nearActor.name} #{nearActor.ID} owner={(nearActor.IsLocal ? "L" : "R" + nearActor.Owner)}", "EXPLOSION");
            }
        }
    }

    [HarmonyPatch(typeof(PhysicsUtil), "SoftExplosionForce")]
    [HarmonyPriority(Priority.First)]
    static class Trace_SoftExplosionForce
    {
        static void Prefix(Rigidbody body)
        {
            if (!AutoTest.Active) return;
            var na = body.GetComponentInParent<NetworkActor>();
            SRMP.Log($"push {body.name} #{na?.ID} owner={(na == null ? "-" : na.IsLocal ? "L" : "R" + na.Owner)}", "EXPLOSION");
        }
    }
}
