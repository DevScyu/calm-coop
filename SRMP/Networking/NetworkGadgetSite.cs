﻿using SRMultiplayer.Packets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace SRMultiplayer.Networking
{
    public class NetworkGadgetSite : MonoBehaviour
    {
        public GadgetSite Site;
        public NetworkRegion Region;

        public bool IsLocal { get { return Region.IsLocal; } }

        private HydroTurret[] m_Turrets;
        private Quaternion[] m_LastSentRotations;
        private PlaybackBuffer[] m_Playbacks; // one per turret
        private byte m_PlaybackOwner; // the region owner whose clock the buffers hold
        private float m_MovementUpdateTimer;

        public HydroTurret[] Turrets { get { return m_Turrets; } }

        private void Awake()
        {
            m_MovementUpdateTimer = UnityEngine.Random.Range(0f, PlaybackBuffer.SendInterval); // so sites don't all send in the same frame
        }

        private void Update()
        {
            if (Site.HasAttached() && (Site.GetAttachedId() == Gadget.Id.HYDRO_TURRET || Site.GetAttachedId() == Gadget.Id.SUPER_HYDRO_TURRET))
            {
                if(m_Turrets == null)
                {
                    m_Turrets = Site.gameObject.GetComponentsInChildren<HydroTurret>(true);
                    m_LastSentRotations = new Quaternion[m_Turrets.Length];
                    m_Playbacks = new PlaybackBuffer[m_Turrets.Length];
                    for (int i = 0; i < m_Turrets.Length; i++)
                    {
                        m_Playbacks[i] = new PlaybackBuffer();
                    }
                    RestartPlayback();
                }
                if (m_PlaybackOwner != Region.Owner)
                {
                    RestartPlayback(); // another clock now
                }
                if(IsLocal)
                {
                    m_MovementUpdateTimer -= Time.deltaTime;
                    if (m_MovementUpdateTimer <= 0)
                    {
                        m_MovementUpdateTimer = Mathf.Max(m_MovementUpdateTimer + PlaybackBuffer.SendInterval, 0f); // keeps step instead of resetting; a hitch doesn't queue up sends
                        if (AnyChange())
                        {
                            var data = new List<PacketGadgetTurrets.TurretData>();
                            for (int i = 0; i < m_Turrets.Length; i++)
                            {
                                m_LastSentRotations[i] = m_Turrets[i].toRotate.rotation;
                                data.Add(new PacketGadgetTurrets.TurretData()
                                {
                                    Index = i,
                                    Rotation = m_Turrets[i].toRotate.rotation
                                });
                            }
                            new PacketGadgetTurrets()
                            {
                                ID = Site.id,
                                Owner = Region.Owner,
                                SendTime = PlaybackBuffer.OwnerNow,
                                Turrets = data
                            }.Send(Lidgren.Network.NetDeliveryMethod.Unreliable);
                        }
                    }
                }
                else
                {
                    for (int i = 0; i < m_Turrets.Length; i++)
                    {
                        m_Playbacks[i].Draw(Time.unscaledDeltaTime, out _, out var rotation, out _);
                        m_Turrets[i].toRotate.rotation = rotation;
                    }
                }
            }
            else
            {
                m_Turrets = null;
            }
        }

        private void RestartPlayback()
        {
            m_PlaybackOwner = Region.Owner;
            for (int i = 0; i < m_Turrets.Length; i++)
            {
                m_LastSentRotations[i] = m_Turrets[i].toRotate.rotation;
                m_Playbacks[i].Restart(Vector3.zero, m_Turrets[i].toRotate.rotation);
            }
        }

        private bool AnyChange()
        {
            for(int i = 0; i < m_Turrets.Length; i++)
            {
                if(Vector3.Distance(m_LastSentRotations[i].eulerAngles, m_Turrets[i].toRotate.eulerAngles) > 0.1f)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Adds the turret rotations the region owner sent, stamped with the owner's clock and the owner ID it believed it had.</summary>
        public void AddSamples(double sendTime, byte owner, List<PacketGadgetTurrets.TurretData> turrets)
        {
            if (owner != Region.Owner || m_Turrets == null)
            {
                return;
            }
            if (m_PlaybackOwner != owner)
            {
                RestartPlayback(); // the owner changed since the last frame; its clock is new
            }
            foreach (var turret in turrets)
            {
                if (turret.Index < m_Turrets.Length)
                {
                    m_Playbacks[turret.Index].Add(sendTime, Vector3.zero, turret.Rotation, 0, Vector3.zero);
                }
            }
        }
    }
}
