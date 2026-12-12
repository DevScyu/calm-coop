using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SRMultiplayer.Networking
{
    /// <summary>
    /// Plays the jump and splat cues of a slime another player owns. Its physics doesn't run here, so both are read off the motion drawn from
    /// the playback buffer: leaving the ground upwards is a jump, and losing more than <see cref="SplatOnImpact.SPLAT_THRESHOLD"/> m/s against something solid is a splat.
    /// No packets: the owner's game plays the same cues from its own physics.
    /// </summary>
    internal class RemoteSlimeCues
    {
        private const float TakeOffSpeed = 1.5f; // upward m/s that counts as leaving the ground; a hop starts at 3 or more
        private const float JumpCooldown = 0.5f; // SlimeRandomMove waits 1 s between hops; the drawn motion jitters, so this is shorter
        private const float ImpactWindow = 0.2f; // seconds; the buffer draws 10 Hz samples, so one impact is spread over about two frames of samples
        private const float SplatCooldown = 0.5f;
        private const float ImpactReach = 2f; // how far from the drawn slime the thing it hit may be: the drawn pose can be a sample behind
        private const float GroundSlack = 0.6f; // beyond the slime's own radius; the slime has already risen a little when the take-off shows
        private const float TeleportDistance = 5f; // moved further than this in one frame is a respawn or region change, not motion
        private const float VacReach = 10f; // a slime this near in front of a remote player's running vacpack is being pulled in or held, which isn't hopping

        private readonly GameObject m_Slime;
        private readonly SlimeAudio m_Audio;
        private readonly SplatOnImpact m_Impact;
        private readonly Queue<KeyValuePair<float, Vector3>> m_History = new Queue<KeyValuePair<float, Vector3>>(); // velocity per frame, newest last
        private Vector3 m_LastPosition;
        private Vector3 m_Velocity;
        private Vector3 m_VelocityOneWindowAgo;
        private float m_Time;
        private float m_NextJumpTime;
        private float m_NextSplatTime;
        private bool m_Started;

        public RemoteSlimeCues(GameObject slime)
        {
            m_Slime = slime;
            m_Audio = slime.GetComponent<SlimeAudio>();
            m_Impact = slime.GetComponent<SplatOnImpact>();
        }

        /// <summary>Forgets the motion so far: the slime was placed, woke up or changed owner, so the next frame has nothing to compare with.</summary>
        public void Restart()
        {
            m_Started = false;
        }

        /// <summary>Takes one drawn frame: the slime is now at this position, deltaTime seconds after the last frame.</summary>
        public void Step(Vector3 position, float deltaTime)
        {
            if (deltaTime <= 0) return;
            if (!m_Started || (position - m_LastPosition).sqrMagnitude > TeleportDistance * TeleportDistance)
            {
                m_Started = true;
                m_LastPosition = position;
                m_Velocity = m_VelocityOneWindowAgo = Vector3.zero;
                m_History.Clear();
                return;
            }

            var before = m_LastPosition;
            var previousVelocity = m_Velocity;
            m_Velocity = (position - before) / deltaTime;
            m_LastPosition = position;
            m_Time += deltaTime;

            m_History.Enqueue(new KeyValuePair<float, Vector3>(m_Time, m_Velocity));
            while (m_History.Count > 0 && m_Time - m_History.Peek().Key >= ImpactWindow)
            {
                m_VelocityOneWindowAgo = m_History.Dequeue().Value;
            }

            if (previousVelocity.y <= TakeOffSpeed && m_Velocity.y > TakeOffSpeed && m_Time >= m_NextJumpTime && StandsOnGround(before))
            {
                m_NextJumpTime = m_Time + JumpCooldown;
                Jump();
            }

            var lost = m_VelocityOneWindowAgo - m_Velocity;
            if (lost.magnitude > SplatOnImpact.SPLAT_THRESHOLD && Vector3.Dot(m_VelocityOneWindowAgo, lost) > 0 && m_Time >= m_NextSplatTime)
            {
                Splat(position, lost);
            }
        }

        private bool StandsOnGround(Vector3 position)
        {
            var reach = 0.5f * m_Slime.transform.lossyScale.y + GroundSlack;
            return Physics.Raycast(position, Vector3.down, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !NearRunningVac(position);
        }

        private static bool NearRunningVac(Vector3 position)
        {
            return Globals.Players.Values.Any(p =>
            {
                if (p.IsLocal || !p.VacActive || p.VacTransform == null) return false;
                var toSlime = position - p.VacTransform.position;
                return toSlime.sqrMagnitude < VacReach * VacReach && Vector3.Dot(p.VacTransform.up, toSlime) > 0f;
            });
        }

        private void Jump()
        {
            if (m_Audio == null) return;
            if (AutoTest.Active) SRMP.Log($"jump #{m_Slime.GetComponent<NetworkActor>().ID} vy={m_Velocity.y:0.0}", "SLIMECUES");
            m_Audio.Play(m_Audio.slimeSounds.jumpCue);
            m_Audio.Play(m_Audio.slimeSounds.voiceJumpCue);
        }

        /// <summary>How fast it was going into the surface just before the hit, along the normal like <see cref="SplatOnImpact"/> measures it: not counting the bounce back, or sliding along the ground.</summary>
        private float FastestInto(Vector3 normal)
        {
            var fastest = Vector3.Dot(m_VelocityOneWindowAgo, -normal);
            foreach (var entry in m_History)
            {
                fastest = Mathf.Max(fastest, Vector3.Dot(entry.Value, -normal));
            }
            return fastest;
        }

        /// <summary>What <see cref="SplatOnImpact.ProcessCollisionEnter"/> does for a hit against something solid and not another body, with the estimated speed in place of the collision's.
        /// The voice cue and wince for a very hard hit are left to the owner's game: it sends the wince (SlimeFaceAnimator_SetTrigger), and its own speed decides, not the estimate.</summary>
        private void Splat(Vector3 position, Vector3 lost)
        {
            if (m_Impact == null || NearRunningVac(position)) return;
            var scale = m_Slime.transform.lossyScale.x;
            if (!Physics.Raycast(position, lost.normalized, out var hit, ImpactReach * scale, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.rigidbody != null) return;

            var speed = FastestInto(hit.normal);
            if (speed <= SplatOnImpact.SPLAT_THRESHOLD) return;

            m_NextSplatTime = m_Time + SplatCooldown;
            if (AutoTest.Active) SRMP.Log($"splat #{m_Slime.GetComponent<NetworkActor>().ID} speed={speed:0.0} was={m_VelocityOneWindowAgo} now={m_Velocity} normal={hit.normal} at {hit.point}", "SLIMECUES");

            var penWall = hit.collider.gameObject.layer == m_Impact.penWallLayer;
            var facing = Quaternion.LookRotation(hit.normal);
            var decal = penWall ? SRBehaviour.SpawnAndPlayFX(m_Impact.splatFXPrefab, hit.point, facing) : SRBehaviour.InstantiateDynamic(m_Impact.splatPrefab, hit.point, facing);
            decal.transform.Rotate(Vector3.forward, Randoms.SHARED.GetFloat(360f), Space.Self);
            var palette = m_Impact.appearanceApplicator.GetAppearancePalette();
            foreach (var recolor in decal.GetComponentsInChildren<RecolorSlimeMaterial>())
            {
                recolor.SetColors(palette.Top, palette.Middle, palette.Bottom);
            }
            if (!penWall)
            {
                var fade = decal.GetComponent<FadeAndDestroySplat>();
                fade.SetScale(scale * Randoms.SHARED.GetInRange(SplatOnImpact.MIN_SCALE_FACTOR, SplatOnImpact.MAX_SCALE_FACTOR) * Mathf.Min(SplatOnImpact.MAX_SPEED_SCALE, Mathf.Pow(speed / SplatOnImpact.SPLAT_THRESHOLD, SplatOnImpact.SPEED_SCALE_POW)));
                fade.SetColors(palette.Top, palette.Middle, palette.Bottom);
            }

            if (m_Audio != null) m_Audio.Play(m_Audio.slimeSounds.splatCue);
        }
    }
}
