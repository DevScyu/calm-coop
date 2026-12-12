using MonomiPark.SlimeRancher.Regions;
using SRMultiplayer.Packets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace SRMultiplayer.Networking
{
    public class NetworkDrone : MonoBehaviour
    {
        public Drone Drone;
        public NetworkRegion Region;

        public bool IsLocal { get { return Region.IsLocal; } }

        private RegionMember m_RegionMember;
        private float m_MovementUpdateTimer;
        private Vector3 m_LastSentPosition;
        private Quaternion m_LastSentRotation;
        private readonly PlaybackBuffer m_Playback = new PlaybackBuffer();
        private byte m_PlaybackOwner; // the region owner whose clock the buffer holds

        private void Awake()
        {
            m_RegionMember = GetComponent<RegionMember>();
            m_MovementUpdateTimer = UnityEngine.Random.Range(0f, PlaybackBuffer.SendInterval); // so drones don't all send in the same frame
        }

        private void OnDestroy()
        {
            Region.OnBecameOwner -= OnBecameOwner;
        }

        private void OnBecameOwner()
        {
            Drone.plexer.ForceRethink();
        }

        private void Start()
        {
            Region.OnBecameOwner += OnBecameOwner;

            RestartPlayback();
        }

        private void RestartPlayback()
        {
            m_PlaybackOwner = Region.Owner;
            m_Playback.Restart(transform.position, transform.rotation);
            m_LastSentPosition = transform.position;
            m_LastSentRotation = transform.rotation;
        }

        private void Update()
        {
            if (m_PlaybackOwner != Region.Owner)
            {
                RestartPlayback(); // another clock now
            }
            if (IsLocal)
            {
                if (Drone?.droneModel?.siteId == null) return; // still being set up; nothing to announce yet
                m_MovementUpdateTimer -= Time.deltaTime;
                if (m_MovementUpdateTimer <= 0)
                {
                    m_MovementUpdateTimer = Mathf.Max(m_MovementUpdateTimer + PlaybackBuffer.SendInterval, 0f); // keeps step instead of resetting; a hitch doesn't queue up sends
                    if (Vector3.Distance(m_LastSentPosition, transform.position) > 0.1f || Vector3.Distance(m_LastSentRotation.eulerAngles, transform.eulerAngles) > 0.1f)
                    {
                        m_LastSentPosition = transform.position;
                        m_LastSentRotation = transform.rotation;

                        new PacketDronePosition()
                        {
                            ID = Drone.droneModel.siteId,
                            Owner = Region.Owner,
                            SendTime = PlaybackBuffer.OwnerNow,
                            Position = transform.position,
                            Rotation = transform.rotation
                        }.Send(Lidgren.Network.NetDeliveryMethod.Unreliable);
                    }
                }
            }
            else
            {
                m_Playback.Draw(Time.unscaledDeltaTime, out var position, out var rotation, out _);
                transform.position = position;
                transform.rotation = rotation;
            }
        }

        /// <summary>Adds a position the region owner sent, stamped with the owner's clock and the owner ID it believed it had.</summary>
        public void AddSample(double sendTime, byte owner, Vector3 position, Quaternion rotation)
        {
            if (owner != Region.Owner)
            {
                return;
            }
            if (m_PlaybackOwner != owner)
            {
                RestartPlayback(); // the owner changed since the last frame; its clock is new
            }
            if (m_RegionMember != null && m_RegionMember.hibernating)
            {
                m_RegionMember.UpdateRegionMembership(true);
            }
            m_Playback.Add(sendTime, position, rotation, 0, transform.position);
        }
    }
}
