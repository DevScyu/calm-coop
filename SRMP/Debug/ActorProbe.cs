#if DEBUG
using Lidgren.Network;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SRMultiplayer.Debugging
{
    /// <summary>
    /// Test builds only: AutoTest's actorprobe and netstats. actorprobe logs once a second, for actors near the
    /// player that another player owns: the highest drawn speed (distance moved in a frame / Time.unscaledDeltaTime,
    /// the same clock playback advances by), the most times one actor's position was written in a single frame
    /// (playback writes once, so this stays 1), and how many actor position packets arrived
    /// after a newer one (by Lidgren's own sequence number). A second line gives the highest drawn speed of any drone and
    /// the highest turn rate of any gadget turret on this game (so a jump when the region owner changes shows too),
    /// and how fast the busiest turret site's packets came in while it turned. A drone that moves more than 0.5 m in one frame is logged as a jump.
    /// For the other players' characters it also logs the highest flat drawn speed and the fastest turn and vacpack aim change in one frame (per second of real time).
    /// </summary>
    public static class ActorProbe
    {
        private static bool m_On;
        private static float m_Radius, m_NextLog;
        private static readonly Dictionary<NetworkActor, Vector3> m_Drawn = new Dictionary<NetworkActor, Vector3>();
        private static readonly Dictionary<int, int> m_FrameOfUpdate = new Dictionary<int, int>();
        private static readonly Dictionary<int, int> m_UpdatesInFrame = new Dictionary<int, int>();
        private static readonly HashSet<int> m_ActorsWithBursts = new HashSet<int>();
        private static readonly Dictionary<NetConnection, int> m_NewestSequence = new Dictionary<NetConnection, int>();
        private static readonly Dictionary<NetworkDrone, Vector3> m_DrawnDrones = new Dictionary<NetworkDrone, Vector3>();
        private static readonly Dictionary<Transform, Quaternion> m_DrawnTurrets = new Dictionary<Transform, Quaternion>();
        private static readonly Dictionary<string, int> m_TurretPackets = new Dictionary<string, int>();
        private static readonly Dictionary<string, float> m_FirstTurretPacket = new Dictionary<string, float>();
        private static readonly Dictionary<string, float> m_LastTurretPacket = new Dictionary<string, float>();
        private static float m_MaxDroneSpeed, m_MaxTurretTurn;
        private static string m_FastestDroneOwner = "-";
        private static readonly Dictionary<NetworkPlayer, PlayerDrawn> m_Players = new Dictionary<NetworkPlayer, PlayerDrawn>();
        private static float m_MaxPlayerSpeed, m_MaxYawRate, m_MaxAimRate;
        private static float m_MaxSpeed;
        private static NetworkActor m_Fastest;
        private static int m_MaxUpdates, m_MaxUpdatesId, m_Packets, m_OutOfOrder;
        private static long m_TotalPackets, m_TotalOutOfOrder;

        private struct PlayerDrawn
        {
            public Vector3 Position;
            public float Yaw, Aim;
        }

        public static void Toggle(string[] a)
        {
            m_On = !(a.Length > 1 && a[1] == "off");
            if (!m_On) { AutoTest.Out("actorprobe off"); return; }
            m_Radius = a.Length > 1 ? float.Parse(a[1]) : 40f;
            m_NextLog = Time.realtimeSinceStartup;
            m_TotalPackets = m_TotalOutOfOrder = 0;
            AutoTest.Out($"actorprobe on radius={m_Radius}");
        }

        public static void Received(PacketType type, NetIncomingMessage im)
        {
            if (!m_On) return;
            if (type == PacketType.GadgetTurrets)
            {
                var at = im.Position;
                var id = new PacketGadgetTurrets(im).ID;
                im.Position = at; // the handler reads the packet again
                m_TurretPackets.TryGetValue(id, out int perSite);
                m_TurretPackets[id] = perSite + 1;
                if (perSite == 0) m_FirstTurretPacket[id] = Time.realtimeSinceStartup;
                m_LastTurretPacket[id] = Time.realtimeSinceStartup;
                return;
            }
            if (type != PacketType.ActorPosition) return;
            m_Packets++;
            m_TotalPackets++;
            var from = im.SenderConnection;
            if (m_NewestSequence.TryGetValue(from, out int newest) && NetUtility.RelativeSequenceNumber(im.m_sequenceNumber, newest) < 0)
            {
                m_OutOfOrder++;
                m_TotalOutOfOrder++;
            }
            else m_NewestSequence[from] = im.m_sequenceNumber;
        }

        public static void Sample(NetworkActor actor)
        {
            if (!m_On || !m_Drawn.ContainsKey(actor)) return;
            m_UpdatesInFrame.TryGetValue(actor.ID, out int count);
            count = m_FrameOfUpdate.TryGetValue(actor.ID, out int frame) && frame == Time.frameCount ? count + 1 : 1;
            m_FrameOfUpdate[actor.ID] = Time.frameCount;
            m_UpdatesInFrame[actor.ID] = count;
            if (count > 1) m_ActorsWithBursts.Add(actor.ID);
            if (count > m_MaxUpdates) { m_MaxUpdates = count; m_MaxUpdatesId = actor.ID; }
        }

        /// <summary>Once per frame, after every NetworkActor.Update has drawn its actor.</summary>
        public static void Tick()
        {
            if (!m_On) return;
            float now = Time.realtimeSinceStartup;
            if (now >= m_NextLog)
            {
                if (m_NextLog > 0 && (m_Drawn.Count > 0 || m_Players.Count > 0)) Log();
                if (m_NextLog > 0 && (m_DrawnDrones.Count > 0 || m_DrawnTurrets.Count > 0)) LogDronesAndTurrets();
                m_NextLog = now + 1f;
                Track();
            }
            if (Time.unscaledDeltaTime <= 0) return;
            foreach (var kv in m_DrawnDrones.ToList())
            {
                if (kv.Key == null) continue;
                var pos = kv.Key.transform.position;
                var droneSpeed = (pos - kv.Value).magnitude / Time.unscaledDeltaTime;
                if ((pos - kv.Value).magnitude > 0.5f) AutoTest.Out($"actorprobe drone jumped {(pos - kv.Value).magnitude:0.00}m in one frame ({Time.unscaledDeltaTime * 1000:0}ms), frame {Time.frameCount}, owner {(kv.Key.IsLocal ? "me" : "R" + kv.Key.Region.Owner)} at {pos}");
                if (droneSpeed > m_MaxDroneSpeed) { m_MaxDroneSpeed = droneSpeed; m_FastestDroneOwner = kv.Key.IsLocal ? "me" : "R" + kv.Key.Region.Owner; }
                m_DrawnDrones[kv.Key] = pos;
            }
            foreach (var kv in m_DrawnTurrets.ToList())
            {
                if (kv.Key == null) continue;
                var rot = kv.Key.rotation;
                m_MaxTurretTurn = Mathf.Max(m_MaxTurretTurn, Quaternion.Angle(rot, kv.Value) / Time.unscaledDeltaTime);
                m_DrawnTurrets[kv.Key] = rot;
            }
            foreach (var kv in m_Players.ToList())
            {
                if (kv.Key == null) continue;
                var drawn = new PlayerDrawn { Position = kv.Key.transform.position, Yaw = kv.Key.transform.eulerAngles.y, Aim = kv.Key.GetWeaponLocation() };
                var moved = drawn.Position - kv.Value.Position;
                m_MaxPlayerSpeed = Mathf.Max(m_MaxPlayerSpeed, new Vector2(moved.x, moved.z).magnitude / Time.unscaledDeltaTime);
                m_MaxYawRate = Mathf.Max(m_MaxYawRate, Mathf.Abs(Mathf.DeltaAngle(kv.Value.Yaw, drawn.Yaw)) / Time.unscaledDeltaTime);
                m_MaxAimRate = Mathf.Max(m_MaxAimRate, Mathf.Abs(drawn.Aim - kv.Value.Aim) / Time.unscaledDeltaTime);
                m_Players[kv.Key] = drawn;
            }
            foreach (var kv in m_Drawn.ToList())
            {
                if (kv.Key == null) continue;
                var pos = kv.Key.transform.position;
                float speed = (pos - kv.Value).magnitude / Time.unscaledDeltaTime;
                if (speed > m_MaxSpeed) { m_MaxSpeed = speed; m_Fastest = kv.Key; }
                m_Drawn[kv.Key] = pos;
            }
        }

        private static void Track()
        {
            var player = SRSingleton<SceneContext>.Instance.Player.transform.position;
            var near = Object.FindObjectsOfType<NetworkActor>()
                .Where(x => x.Owner != 0 && !x.IsLocal && (x.transform.position - player).magnitude <= m_Radius).ToList();
            foreach (var gone in m_Drawn.Keys.Except(near).ToList()) m_Drawn.Remove(gone);
            foreach (var added in near.Except(m_Drawn.Keys)) m_Drawn[added] = added.transform.position;

            var drones = Object.FindObjectsOfType<NetworkDrone>().ToList();
            foreach (var gone in m_DrawnDrones.Keys.Except(drones).ToList()) m_DrawnDrones.Remove(gone);
            foreach (var added in drones.Except(m_DrawnDrones.Keys)) m_DrawnDrones[added] = added.transform.position;

            var turrets = Object.FindObjectsOfType<NetworkGadgetSite>().Where(s => s.Turrets != null).SelectMany(s => s.Turrets).Select(t => t.toRotate).ToList();
            foreach (var gone in m_DrawnTurrets.Keys.Except(turrets).ToList()) m_DrawnTurrets.Remove(gone);
            foreach (var added in turrets.Except(m_DrawnTurrets.Keys)) m_DrawnTurrets[added] = added.rotation;
            var others = Globals.Players.Values.Where(p => !p.IsLocal && p.PlayerObj != null).ToList();
            foreach (var gone in m_Players.Keys.Except(others).ToList()) m_Players.Remove(gone);
            foreach (var added in others.Except(m_Players.Keys)) m_Players[added] = new PlayerDrawn { Position = added.transform.position, Yaw = added.transform.eulerAngles.y, Aim = added.GetWeaponLocation() };
        }

        private static void Log()
        {
            AutoTest.Out($"actorprobe actors={m_Drawn.Count} maxSpeed={m_MaxSpeed:0.00}m/s ({(m_Fastest == null ? "-" : m_Fastest.name + " #" + m_Fastest.ID)}) " +
                $"maxUpdatesInFrame={m_MaxUpdates} (#{m_MaxUpdatesId}) actorsWithBursts={m_ActorsWithBursts.Count} " +
                $"packets={m_Packets} outOfOrder={m_OutOfOrder} totalOutOfOrder={m_TotalOutOfOrder}/{m_TotalPackets} " +
                $"players={m_Players.Count}{OtherPlayer()} playerMaxSpeed={m_MaxPlayerSpeed:0.00}m/s (flat) maxYawRate={m_MaxYawRate:0}deg/s maxAimRate={m_MaxAimRate:0.00}/s");
            m_MaxPlayerSpeed = m_MaxYawRate = m_MaxAimRate = 0;
            m_MaxSpeed = 0;
            m_Fastest = null;
            m_MaxUpdates = m_Packets = m_OutOfOrder = 0;
            m_ActorsWithBursts.Clear();
        }

        private static void LogDronesAndTurrets()
        {
            var rates = m_TurretPackets.Where(kv => kv.Value >= 3).Select(kv => (kv.Value - 1) / (m_LastTurretPacket[kv.Key] - m_FirstTurretPacket[kv.Key])).ToList();
            AutoTest.Out($"actorprobe drones={m_DrawnDrones.Count} maxDroneSpeed={m_MaxDroneSpeed:0.00}m/s (owner {m_FastestDroneOwner}) turrets={m_DrawnTurrets.Count} maxTurretTurn={m_MaxTurretTurn:0}deg/s " +
                $"turretPackets={m_TurretPackets.Values.Sum()} turretRate={(rates.Count == 0 ? "-" : rates.Max().ToString("0.0") + "/s")}");
            m_MaxDroneSpeed = m_MaxTurretTurn = 0;
            m_TurretPackets.Clear();
            m_FirstTurretPacket.Clear();
            m_LastTurretPacket.Clear();
        }

        private static string OtherPlayer()
        {
            var other = m_Players.Keys.FirstOrDefault(x => x != null);
            if (other == null) return "";
            var at = other.transform.position;
            return $" ({other.Username} at {at.x:0.0} {at.y:0.0} {at.z:0.0} yaw {other.transform.eulerAngles.y:0})";
        }

        public static void NetStats()
        {
            var connections = Globals.IsServer ? NetworkServer.Instance.m_Server.Connections : new List<NetConnection>(new[] { SRSingleton<NetworkClient>.Instance.Connection }.Where(c => c != null));
            if (connections.Count == 0) AutoTest.Out("netstats: not connected");
            foreach (var c in connections)
            {
                var s = c.Statistics;
                int unsent = c.m_sendChannels.Where(ch => ch != null).Sum(ch => ch.QueuedSendsCount);
                AutoTest.Out($"netstats {(Globals.IsServer ? "to " + c.RemoteEndPoint : "to host")} rtt={c.AverageRoundtripTime * 1000:0}ms clockOffset={c.RemoteTimeOffset * 1000:0.0}ms " +
                    $"packets sent={s.SentPackets} received={s.ReceivedPackets} messages sent={s.SentMessages} received={s.ReceivedMessages} " +
                    $"bytes sent={s.SentBytes} received={s.ReceivedBytes} resent={s.ResentMessages} dropped={s.DroppedMessages} unsent={unsent}");
            }
        }
    }
}
#endif
