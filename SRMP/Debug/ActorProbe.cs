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
    /// after a newer one (by Lidgren's own sequence number).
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
        private static float m_MaxSpeed;
        private static NetworkActor m_Fastest;
        private static int m_MaxUpdates, m_MaxUpdatesId, m_Packets, m_OutOfOrder;
        private static long m_TotalPackets, m_TotalOutOfOrder;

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
            if (!m_On || type != PacketType.ActorPosition) return;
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
                if (m_NextLog > 0 && m_Drawn.Count > 0) Log();
                m_NextLog = now + 1f;
                Track();
            }
            if (Time.unscaledDeltaTime <= 0) return;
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
        }

        private static void Log()
        {
            AutoTest.Out($"actorprobe actors={m_Drawn.Count} maxSpeed={m_MaxSpeed:0.00}m/s ({(m_Fastest == null ? "-" : m_Fastest.name + " #" + m_Fastest.ID)}) " +
                $"maxUpdatesInFrame={m_MaxUpdates} (#{m_MaxUpdatesId}) actorsWithBursts={m_ActorsWithBursts.Count} " +
                $"packets={m_Packets} outOfOrder={m_OutOfOrder} totalOutOfOrder={m_TotalOutOfOrder}/{m_TotalPackets}");
            m_MaxSpeed = 0;
            m_Fastest = null;
            m_MaxUpdates = m_Packets = m_OutOfOrder = 0;
            m_ActorsWithBursts.Clear();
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
