using DG.Tweening;
using MonomiPark.SlimeRancher.Regions;
using SRMultiplayer.Packets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace SRMultiplayer.Networking
{
    public class NetworkActor : MonoBehaviour
    {
        public int ID { get; internal set; }
        public byte Owner;
        public ushort Ident;
        public byte RegionSet;
        public bool IsLocal { get { return Owner == Globals.LocalID; } }
        public List<NetworkPlayer> KnownPlayers = new List<NetworkPlayer>();

        private const float SendInterval = 0.1f;
        private const double PlaybackDelay = 0.2; // how far in the past an actor another player owns is drawn
        private const double DriftTolerance = 0.1; // how far playback may be off its delay before it speeds up or slows down
        private const double CatchUpSpeed = 1.02;
        private const double SlowDownSpeed = 0.96;
        private const double SnapBehind = 1.0; // seconds behind the newest sample before the actor snaps to it
        private const float SnapDistance = 10f;
        private const double StationaryGap = 0.5; // a longer gap between samples, with the actor barely further on, means the owner sent nothing because the actor stood still
        private const float StationaryJump = 1f; // further than this in 0.1 s is faster than any actor moves: packets were lost while it moved, so play the gap back as it came
        private const int MaxSamples = 16;

        private struct Sample
        {
            public double Time;
            public Vector3 Position;
            public Quaternion Rotation;
        }

        // the owner's clock, started once; sent with every position so receivers can play it back at its own pace
        private static readonly System.Diagnostics.Stopwatch s_OwnerClock = System.Diagnostics.Stopwatch.StartNew();

        private Rigidbody m_Rigidbody;
        private RegionMember m_RegionMember;
        private float m_MovementUpdateTimer;
        private Vector3 m_LastSentPosition;
        private Quaternion m_LastSentRotation;
        private readonly List<Sample> m_Samples = new List<Sample>(); // in send-time order; empty until the first sample after a restart
        private Vector3 m_RestartPosition;
        private Quaternion m_RestartRotation;
        private double m_PlaybackTime; // on the owner's clock
        private double m_PlaybackSpeed = 1;
        private Dictionary<SlimeEmotions.Emotion, float> m_PreviousEmotions = new Dictionary<SlimeEmotions.Emotion, float>();

        public Reproduce Reproduce;
        public SlimeEat SlimeEat;
        public ResourceCycle ResourceCycle;
        public DestroyPlortAfterTime DestroyPlortAfterTime;

        private void Awake()
        {
            m_Rigidbody = GetComponentInChildren<Rigidbody>();
            m_RegionMember = GetComponent<RegionMember>();
            Reproduce = GetComponent<Reproduce>();
            SlimeEat = GetComponent<SlimeEat>();
            ResourceCycle = GetComponent<ResourceCycle>();
            DestroyPlortAfterTime = GetComponent<DestroyPlortAfterTime>();

            m_PreviousEmotions.Add(SlimeEmotions.Emotion.AGITATION, 0);
            m_PreviousEmotions.Add(SlimeEmotions.Emotion.FEAR, 0);
            m_PreviousEmotions.Add(SlimeEmotions.Emotion.HUNGER, 0);

            m_MovementUpdateTimer = UnityEngine.Random.Range(0f, SendInterval); // so actors don't all send in the same frame
        }

        private void OnEnable()
        {
            RestartPlayback(transform.position, transform.rotation); // waking from hibernation; spawn handlers set ID and Owner only after this runs
            if (Owner == 0)
            {
                TakeOwnership();
            }
        }

        private void OnDisable()
        {
            if (IsLocal)
            {
                DropOwnership();
            }
        }

        private void Update()
        {
            if (IsLocal)
            {
                m_MovementUpdateTimer -= Time.deltaTime;
                if (m_MovementUpdateTimer <= 0)
                {
                    m_MovementUpdateTimer = Mathf.Max(m_MovementUpdateTimer + SendInterval, 0f); // keeps step instead of resetting; a hitch doesn't queue up sends
                    if (Vector3.Distance(m_LastSentPosition, transform.position) > 0.1f || Vector3.Distance(m_LastSentRotation.eulerAngles, transform.eulerAngles) > 0.1f)
                    {
                        m_LastSentPosition = transform.position;
                        m_LastSentRotation = transform.rotation;

                        new PacketActorPosition()
                        {
                            ID = ID,
                            Owner = Owner,
                            SendTime = s_OwnerClock.Elapsed.TotalSeconds,
                            Position = transform.position,
                            Rotation = transform.rotation
                        }.Send(Lidgren.Network.NetDeliveryMethod.Unreliable);
                    }

                    if (SlimeEat != null &&
                        (!Utils.CloseEnoughForMe(SlimeEat.emotions.GetCurr(SlimeEmotions.Emotion.AGITATION), m_PreviousEmotions[SlimeEmotions.Emotion.AGITATION], 0.1f) ||
                        !Utils.CloseEnoughForMe(SlimeEat.emotions.GetCurr(SlimeEmotions.Emotion.FEAR), m_PreviousEmotions[SlimeEmotions.Emotion.FEAR], 0.1f) ||
                        !Utils.CloseEnoughForMe(SlimeEat.emotions.GetCurr(SlimeEmotions.Emotion.HUNGER), m_PreviousEmotions[SlimeEmotions.Emotion.HUNGER], 0.1f)))
                    {
                        m_PreviousEmotions[SlimeEmotions.Emotion.AGITATION] = SlimeEat.emotions.GetCurr(SlimeEmotions.Emotion.AGITATION);
                        m_PreviousEmotions[SlimeEmotions.Emotion.FEAR] = SlimeEat.emotions.GetCurr(SlimeEmotions.Emotion.FEAR);
                        m_PreviousEmotions[SlimeEmotions.Emotion.HUNGER] = SlimeEat.emotions.GetCurr(SlimeEmotions.Emotion.HUNGER);

                        new PacketActorEmotions()
                        {
                            ID = ID,
                            Fear = m_PreviousEmotions[SlimeEmotions.Emotion.FEAR],
                            Agitation = m_PreviousEmotions[SlimeEmotions.Emotion.AGITATION],
                            Hunger = m_PreviousEmotions[SlimeEmotions.Emotion.HUNGER]
                        }.Send();
                    }
                }
            }
            else
            {
                if (m_Rigidbody != null)
                {
                    m_Rigidbody.velocity = Vector3.zero;
                }

                DrawFromBuffer();
            }
        }

        private void DrawFromBuffer()
        {
            var position = m_RestartPosition;
            var rotation = m_RestartRotation;
            if (m_Samples.Count > 0)
            {
                m_PlaybackTime = Math.Min(m_PlaybackTime + Time.unscaledDeltaTime * m_PlaybackSpeed, m_Samples[m_Samples.Count - 1].Time); // real time, since Time.deltaTime is capped during a hitch; waits for late samples instead of overshooting them
                while (m_Samples.Count > 1 && m_Samples[1].Time <= m_PlaybackTime)
                {
                    m_Samples.RemoveAt(0);
                }
                var from = m_Samples[0];
                position = from.Position;
                rotation = from.Rotation;
                if (m_Samples.Count > 1 && m_PlaybackTime > from.Time)
                {
                    var to = m_Samples[1];
                    var t = (float)((m_PlaybackTime - from.Time) / (to.Time - from.Time));
                    position = Vector3.Lerp(from.Position, to.Position, t);
                    rotation = Quaternion.Slerp(from.Rotation, to.Rotation, t);
                }
            }
            transform.position = position;
            transform.rotation = rotation;
#if DEBUG
            Debugging.ActorProbe.Sample(this);
#endif
        }

        /// <summary>Starts playback over from this pose: the actor stays drawn where it is until the first sample on the owner's clock arrives.</summary>
        private void RestartPlayback(Vector3 position, Quaternion rotation)
        {
            m_Samples.Clear();
            m_RestartPosition = position;
            m_RestartRotation = rotation;
            m_PlaybackSpeed = 1;
            m_LastSentPosition = position;
            m_LastSentRotation = rotation;
        }

        /// <summary>Puts the actor at this pose at once (spawn, region snapshot) and restarts playback from it.</summary>
        public void PlaceAt(Vector3 position, Quaternion rotation)
        {
            transform.position = position;
            transform.rotation = rotation;
            RestartPlayback(position, rotation);
            WakeFromHibernation();
        }

        /// <summary>Adds a position the owner sent, stamped with the owner's clock and the owner ID it believed it had.</summary>
        public void AddSample(double sendTime, byte owner, Vector3 position, Quaternion rotation)
        {
            if (owner != Owner)
            {
                return;
            }
            if (!isActiveAndEnabled)
            {
                transform.position = position; // hibernating: stay on the owner's latest pose so waking restarts playback from it
                transform.rotation = rotation;
            }
            WakeFromHibernation();
            if (!isActiveAndEnabled)
            {
                return;
            }
            if (m_Samples.Count > 0 && sendTime <= m_Samples[m_Samples.Count - 1].Time)
            {
                return;
            }

            var stoodStill = m_Samples.Count > 0 && sendTime - m_Samples[m_Samples.Count - 1].Time > StationaryGap && Vector3.Distance(position, m_Samples[m_Samples.Count - 1].Position) < StationaryJump;
            var farAway = Vector3.Distance(position, transform.position) > SnapDistance;
            var tooFarBehind = m_Samples.Count > 0 && !stoodStill && sendTime - m_PlaybackTime - PlaybackDelay > SnapBehind;
            if (farAway || tooFarBehind)
            {
                transform.position = position;
                transform.rotation = rotation;
                RestartPlayback(position, rotation);
            }

            if (m_Samples.Count == 0)
            {
                m_PlaybackTime = sendTime - PlaybackDelay;
                m_Samples.Add(new Sample { Time = m_PlaybackTime, Position = m_RestartPosition, Rotation = m_RestartRotation });
            }
            else if (stoodStill)
            {
                // the actor stood still: move the motion not yet drawn up to just before now, so the timeline skips only the still part
                var skip = sendTime - PlaybackDelay - m_Samples[m_Samples.Count - 1].Time;
                for (int i = 0; i < m_Samples.Count; i++)
                {
                    var moved = m_Samples[i];
                    moved.Time += skip;
                    m_Samples[i] = moved;
                }
                m_PlaybackTime += skip;
                var held = m_Samples[m_Samples.Count - 1];
                m_Samples.Add(new Sample { Time = sendTime - SendInterval, Position = held.Position, Rotation = held.Rotation });
            }
            m_Samples.Add(new Sample { Time = sendTime, Position = position, Rotation = rotation });
            while (m_Samples.Count > MaxSamples)
            {
                m_Samples.RemoveAt(0);
            }

            var drift = sendTime - m_PlaybackTime - PlaybackDelay;
            m_PlaybackSpeed = drift > DriftTolerance ? CatchUpSpeed : drift < -DriftTolerance ? SlowDownSpeed : 1;
        }

        private void WakeFromHibernation()
        {
            if (m_RegionMember != null && m_RegionMember.hibernating)
            {
                m_RegionMember.UpdateRegionMembership(true);
            }
        }

        public void TakeOwnership()
        {
            if (Globals.IsServer)
            {
                SetOwnership(Globals.LocalID);
            }

            new PacketActorOwner()
            {
                ID = ID,
                Owner = Globals.LocalID
            }.Send();
        }

        public void DropOwnership()
        {
            SetOwnership(0);

            new PacketActorOwner()
            {
                ID = ID,
                Owner = 0
            }.Send();
        }

        public void SetOwnership(byte id)
        {
            if (id != Owner)
            {
                NetworkActorFX.ClearMoods(this);
                RestartPlayback(transform.position, transform.rotation);
            }
            Owner = id;

            if (Owner != Globals.LocalID)
            {
                if (SRSingleton<SceneContext>.Instance != null && SRSingleton<SceneContext>.Instance.Player != null) // the scene context is gone while the world unloads
                {
                    var weapon = SRSingleton<SceneContext>.Instance.Player.GetComponentInChildren<WeaponVacuum>();
                    if (weapon != null && weapon.held != null && weapon.held.GetComponent<NetworkActor>() != null && weapon.held.GetComponent<NetworkActor>().ID == ID)
                    {
                        weapon.DropAllVacced();
                    }
                }
            }
            else
            {
                if (m_Rigidbody != null)
                {
                    m_Rigidbody.velocity = Vector3.zero;
                }
            }

            if (Owner == 0 && gameObject.activeInHierarchy)
            {
                TakeOwnership();
            }
        }

        internal void OnDestroyEffect()
        {
            var slimeKey = GetComponentInChildren<SlimeKey>();
            if (slimeKey != null)
            {
                if (slimeKey.pickupFX != null)
                {
                    SRBehaviour.SpawnAndPlayFX(slimeKey.pickupFX, slimeKey.transform.position, slimeKey.transform.rotation);
                }
            }
            var destroyOnTouching = GetComponentInChildren<DestroyOnTouching>();
            if (destroyOnTouching != null)
            {
                if (destroyOnTouching.destroyFX != null)
                {
                    SRBehaviour.SpawnAndPlayFX(destroyOnTouching.destroyFX, destroyOnTouching.transform.position, destroyOnTouching.transform.rotation);
                }
            }
            var exchangeBreakOnImpact = GetComponentInChildren<ExchangeBreakOnImpact>();
            if (exchangeBreakOnImpact != null)
            {
                SRMP.Log("Exchange Box Broke!", "ACTOR");
                SRBehaviour.SpawnAndPlayFX(exchangeBreakOnImpact.breakFX, exchangeBreakOnImpact.gameObject.transform.position, exchangeBreakOnImpact.gameObject.transform.rotation);
            }
            var breakOnImpact = GetComponentInChildren<BreakOnImpactBase>();
            if (breakOnImpact != null)
            {
                SRBehaviour.SpawnAndPlayFX(breakOnImpact.breakFX, breakOnImpact.gameObject.transform.position, breakOnImpact.gameObject.transform.rotation);
            }
            var quicksilver = GetComponentInChildren<QuicksilverPlortCollector>();
            if (quicksilver != null)
            {
                if (quicksilver.destroyFX != null)
                {
                    SRBehaviour.SpawnAndPlayFX(quicksilver.destroyFX, quicksilver.transform.position, Quaternion.identity);
                }
                SECTR_AudioSystem.Play(quicksilver.onCollectionCue, quicksilver.transform.position, false);
            }
        }
    }
}
