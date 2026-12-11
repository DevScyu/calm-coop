using SRMultiplayer.Packets;
using System;
using System.Linq;
using UnityEngine;

namespace SRMultiplayer.Networking
{
    /// <summary>
    /// calm-coop fix for "upgrades sometimes don't get applied to all players".
    /// Upstream only sent an upgrade once, when it was bought; if that packet was dropped (for example
    /// a handler threw because the receiver was still loading) nothing ever re-sent it. Every peer now
    /// periodically re-announces everything it has: personal upgrades, unlocked-but-unbought upgrades
    /// and land-plot upgrades. All receivers ignore what they already have (PlayerState.AddUpgrade and
    /// the plot handlers are idempotent), so this only ever fills gaps.
    /// </summary>
    public class UpgradeResync : MonoBehaviour
    {
        public const float PlayerInterval = 60f, PlotInterval = 120f, FirstDelay = 10f;
        private float m_NextPlayer = -1, m_NextPlot = -1;
        private bool m_WasReady;

        private static bool Ready => Globals.IsMultiplayer && Globals.GameLoaded && (Globals.IsServer || Globals.ClientLoaded);

        private void Update()
        {
            bool ready = Ready;
            if (ready && !m_WasReady)
            {
                // Shortly after joining or hosting, so anything bought while someone was loading is filled in.
                m_NextPlayer = m_NextPlot = Time.realtimeSinceStartup + FirstDelay;
            }
            m_WasReady = ready;
            if (!ready) return;

            float now = Time.realtimeSinceStartup;
            if (now >= m_NextPlayer) { m_NextPlayer = now + PlayerInterval; SendPlayerUpgrades(); }
            if (now >= m_NextPlot) { m_NextPlot = now + PlotInterval; SendPlotUpgrades(); }
        }

        public static void SendPlayerUpgrades()
        {
            try
            {
                var model = SRSingleton<SceneContext>.Instance.PlayerState.model;
                foreach (var upgrade in model.upgrades.ToList())
                    new PacketPlayerUpgrade() { Upgrade = (byte)upgrade }.Send();
                foreach (var upgrade in model.availUpgrades.ToList())
                    new PacketPlayerUpgradeUnlock() { Upgrade = (byte)upgrade }.Send();
                SRMP.Log($"Upgrade resync: sent {model.upgrades.Count} owned, {model.availUpgrades.Count} unlocked");
            }
            catch (Exception e) { SRMP.Log("Upgrade resync failed: " + e.Message); }
        }

        public static void SendPlotUpgrades()
        {
            try
            {
                int n = 0;
                foreach (var kv in SRSingleton<SceneContext>.Instance.GameModel.AllLandPlots().ToList())
                    foreach (var upgrade in kv.Value.upgrades.ToList())
                    {
                        new PacketLandPlotUpgrade() { ID = kv.Key, Upgrade = (byte)upgrade }.Send();
                        n++;
                    }
                SRMP.Log($"Plot upgrade resync: sent {n}");
            }
            catch (Exception e) { SRMP.Log("Plot upgrade resync failed: " + e.Message); }
        }
    }
}
