using HarmonyLib;
using SRMultiplayer.Networking;
using System.Collections.Generic;
using UnityEngine;

namespace SRMultiplayer.Patches
{
    /// <summary>
    /// calm-coop fix for "drones get stuck".
    ///
    /// Cause (from SR1's code): DroneProgram waits for the drone animator's OnStateExit callback to leave
    /// its ACTION_PRE / ACTION_POST states, and DroneAnimator.SetAnimation starts by clearing every pending
    /// callback. Upstream let the non-owner run most of the drone (behaviour selection, rest, dump-ammo,
    /// region-change resets) and applied the other player's animation packets even on the owner, so a
    /// remote SetAnimation could wipe the owner's pending callback and the program then waited forever.
    ///
    /// Fix (same idea as Ranching Together's drone handling in SR2):
    ///  1. Only the owner runs the drone's whole behaviour tick; the other player just follows packets.
    ///  2. Only the owner resets the drone when it leaves its region (that reset also empties its cargo).
    ///  3. Animation packets are ignored by the owner (see DroneAuthority.ShouldApplyRemoteAnimation).
    ///  4. A watchdog on the owner unsticks a drone left waiting on an animation (DroneWatchdog).
    /// </summary>
    public static class DroneAuthority
    {
        public static bool IsOwnedHere(Component c)
        {
            if (!Globals.IsMultiplayer) return true;
            var netDrone = c.GetComponentInParent<NetworkDrone>();
            return netDrone == null || netDrone.Region == null || netDrone.IsLocal;
        }

        /// The owner already plays its own animations; a remote one would clear its pending callbacks.
        public static bool ShouldApplyRemoteAnimation(Drone drone) => drone == null || !IsOwnedHere(drone);
    }

    [HarmonyPatch(typeof(DroneSubbehaviourPlexer), "RegistryFixedUpdate")]
    static class DroneSubbehaviourPlexer_RegistryFixedUpdate
    {
        /// <summary>Test diagnostics: how many owner-side ticks each drone has run.</summary>
        internal static readonly System.Collections.Generic.Dictionary<int, int> Ticks = new System.Collections.Generic.Dictionary<int, int>();

        static bool Prefix(DroneSubbehaviourPlexer __instance)
        {
            if (!DroneAuthority.IsOwnedHere(__instance)) return false;
            var id = __instance.GetInstanceID();
            Ticks.TryGetValue(id, out var n);
            Ticks[id] = n + 1;
            return true;
        }
    }

    [HarmonyPatch(typeof(Drone), "OnRegionsChanged")]
    static class Drone_OnRegionsChanged
    {
        static bool Prefix(Drone __instance) => Globals.HandlePacket || DroneAuthority.IsOwnedHere(__instance);
    }

    /// <summary>
    /// Owner-side safety net: if a drone program or dump sits in an animation-wait state for too long,
    /// make it re-think (keeps its cargo). If that keeps happening, send it home to its station.
    /// </summary>
    public class DroneWatchdog : MonoBehaviour
    {
        public const float StuckSeconds = 10f;
        private Drone m_Drone;
        private object m_Behaviour;
        private string m_State;
        private float m_Since;
        private readonly List<float> m_Recoveries = new List<float>();
        public const float NoProgressSeconds = 30f;
        private Vector3 m_PathCheckPos;
        private float m_PathCheckSince;

        private void Awake() => m_Drone = GetComponent<Drone>();

        private static string WaitState(DroneSubbehaviour b)
        {
            if (b is DroneProgram p)
            {
                var s = p.state.ToString();
                return s == "ACTION_PRE" || s == "ACTION_POST" ? s : null;
            }
            if (b is DroneSubbehaviourDumpAmmo d)
            {
                var s = d.state.ToString();
                return s == "ANIMATE" ? s : null;
            }
            return null;
        }

        /// <summary>
        /// A pathing drone is moved by physics forces, so it must not be kinematic. Vanilla guarantees this
        /// (every Deselected clears it), but a drone that was docked while the other player simulated it can
        /// come back to its owner still kinematic and then hangs in mid-air forever. Also re-think a drone that
        /// has not moved for a long time while pathing.
        /// </summary>
        private void CheckPathing(DroneSubbehaviour behaviour)
        {
            var p = behaviour as DroneProgram;
            var pathing = p != null && p.state.ToString() == "PATHING";
            if (!pathing) { m_PathCheckSince = Time.time; m_PathCheckPos = transform.position; return; }

            var rb = m_Drone.movement.rigidbody;
            if (rb.isKinematic)
            {
                rb.isKinematic = false;
                m_Drone.upright.enabled = true;
                SRMP.Log($"Drone {m_Drone.droneModel?.siteId} was locked in place while flying ({behaviour.GetType().Name}): unlocked it");
            }

            if ((transform.position - m_PathCheckPos).sqrMagnitude > 1f) { m_PathCheckSince = Time.time; m_PathCheckPos = transform.position; return; }
            if (Time.time - m_PathCheckSince < NoProgressSeconds) return;
            SRMP.Log($"Drone {m_Drone.droneModel?.siteId} has not moved for {NoProgressSeconds}s while flying ({behaviour.GetType().Name}): re-thinking");
            m_PathCheckSince = Time.time;
            m_Drone.plexer.ForceRethink();
        }

        private void FixedUpdate()
        {
            if (!Globals.IsMultiplayer || m_Drone == null || m_Drone.plexer == null || !DroneAuthority.IsOwnedHere(m_Drone)) { m_State = null; return; }

            var behaviour = m_Drone.plexer.currBehaviour;
            CheckPathing(behaviour);
            var state = behaviour != null ? WaitState(behaviour) : null;
            if (state == null || !ReferenceEquals(behaviour, m_Behaviour) || state != m_State)
            {
                m_Behaviour = behaviour; m_State = state; m_Since = Time.time;
                return;
            }
            if (Time.time - m_Since < StuckSeconds) return;

            m_Recoveries.RemoveAll(t => Time.time - t > 120f);
            m_Recoveries.Add(Time.time);
            if (m_Recoveries.Count >= 3)
            {
                SRMP.Log($"Drone {m_Drone.droneModel?.siteId} stuck in {behaviour.GetType().Name}.{state} again: sending it home");
                m_Recoveries.Clear();
                m_Drone.ForceResting(true);
            }
            else
            {
                SRMP.Log($"Drone {m_Drone.droneModel?.siteId} stuck in {behaviour.GetType().Name}.{state} for {StuckSeconds}s: re-thinking");
                m_Drone.plexer.ForceRethink();
            }
            m_Behaviour = null; m_State = null;
        }
    }
}
