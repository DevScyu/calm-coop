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

        private Rigidbody m_Rigidbody;
        private RegionMember m_RegionMember;
        private float m_MovementUpdateTimer;
        private Vector3 m_LastSentPosition;
        private Quaternion m_LastSentRotation;
        private readonly PlaybackBuffer m_Playback = new PlaybackBuffer();
        private RemoteSlimeCues m_Cues; // slimes only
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
            if (GetComponent<SlimeAudio>() != null)
            {
                m_Cues = new RemoteSlimeCues(gameObject);
            }

            m_PreviousEmotions.Add(SlimeEmotions.Emotion.AGITATION, 0);
            m_PreviousEmotions.Add(SlimeEmotions.Emotion.FEAR, 0);
            m_PreviousEmotions.Add(SlimeEmotions.Emotion.HUNGER, 0);

            m_MovementUpdateTimer = UnityEngine.Random.Range(0f, PlaybackBuffer.SendInterval); // so actors don't all send in the same frame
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
                    m_MovementUpdateTimer = Mathf.Max(m_MovementUpdateTimer + PlaybackBuffer.SendInterval, 0f); // keeps step instead of resetting; a hitch doesn't queue up sends
                    if (Vector3.Distance(m_LastSentPosition, transform.position) > 0.1f || Vector3.Distance(m_LastSentRotation.eulerAngles, transform.eulerAngles) > 0.1f)
                    {
                        m_LastSentPosition = transform.position;
                        m_LastSentRotation = transform.rotation;

                        new PacketActorPosition()
                        {
                            ID = ID,
                            Owner = Owner,
                            SendTime = PlaybackBuffer.OwnerNow,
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
            m_Playback.Draw(Time.unscaledDeltaTime, out var position, out var rotation, out _);
            transform.position = position;
            transform.rotation = rotation;
            m_Cues?.Step(position, Time.unscaledDeltaTime);
#if DEBUG
            Debugging.ActorProbe.Sample(this);
#endif
        }

        private void RestartPlayback(Vector3 position, Quaternion rotation)
        {
            m_Playback.Restart(position, rotation);
            m_Cues?.Restart();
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
            if (m_Playback.Add(sendTime, position, rotation, 0, transform.position))
            {
                transform.position = position;
                transform.rotation = rotation;
            }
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
