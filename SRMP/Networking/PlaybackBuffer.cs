using System;
using System.Collections.Generic;
using UnityEngine;

namespace SRMultiplayer.Networking
{
    /// <summary>
    /// Plays one pose (a position and a rotation) another player owns back from timestamped samples, a little in the past,
    /// at the speed the owner really moved it. Actors, drones and each gadget turret use one.
    /// </summary>
    public class PlaybackBuffer
    {
        public const float SendInterval = 0.1f;
        private const double PlaybackDelay = 0.2; // how far in the past a pose another player owns is drawn
        private const double DriftTolerance = 0.1; // how far playback may be off its delay before it speeds up or slows down
        private const double CatchUpSpeed = 1.02;
        private const double SlowDownSpeed = 0.96;
        private const double SnapBehind = 1.0; // seconds behind the newest sample before playback snaps to it
        private const float SnapDistance = 10f;
        private const double StationaryGap = 0.5; // a longer gap between samples, with the pose barely further on, means the owner sent nothing because it stood still
        private const float StationaryJump = 1f; // further than this in 0.1 s is faster than anything moves: packets were lost while it moved, so play the gap back as it came
        private const int MaxSamples = 16;

        private struct Sample
        {
            public double Time;
            public Vector3 Position;
            public Quaternion Rotation;
        }

        // the owner's clock, started once; sent with every sample so receivers can play it back at its own pace
        private static readonly System.Diagnostics.Stopwatch s_OwnerClock = System.Diagnostics.Stopwatch.StartNew();

        private readonly List<Sample> m_Samples = new List<Sample>(); // in send-time order; empty until the first sample after a restart
        private Vector3 m_RestartPosition;
        private Quaternion m_RestartRotation;
        private double m_PlaybackTime; // on the owner's clock
        private double m_PlaybackSpeed = 1;

        public static double OwnerClock { get { return s_OwnerClock.Elapsed.TotalSeconds; } }

        /// <summary>Starts playback over from this pose: it stays drawn there until the first sample on the owner's clock arrives.</summary>
        public void Restart(Vector3 position, Quaternion rotation)
        {
            m_Samples.Clear();
            m_RestartPosition = position;
            m_RestartRotation = rotation;
            m_PlaybackSpeed = 1;
        }

        /// <summary>Adds a sample stamped with the owner's clock. drawnPosition is where the pose is drawn now, to tell a teleport from a move.</summary>
        public void Add(double sendTime, Vector3 position, Quaternion rotation, Vector3 drawnPosition)
        {
            if (m_Samples.Count > 0 && sendTime <= m_Samples[m_Samples.Count - 1].Time)
            {
                return;
            }

            var stoodStill = m_Samples.Count > 0 && sendTime - m_Samples[m_Samples.Count - 1].Time > StationaryGap && Vector3.Distance(position, m_Samples[m_Samples.Count - 1].Position) < StationaryJump;
            var farAway = Vector3.Distance(position, drawnPosition) > SnapDistance;
            var tooFarBehind = m_Samples.Count > 0 && !stoodStill && sendTime - m_PlaybackTime - PlaybackDelay > SnapBehind;
            if (farAway || tooFarBehind)
            {
                Restart(position, rotation);
            }

            if (m_Samples.Count == 0)
            {
                m_PlaybackTime = sendTime - PlaybackDelay;
                m_Samples.Add(new Sample { Time = m_PlaybackTime, Position = m_RestartPosition, Rotation = m_RestartRotation });
            }
            else if (stoodStill)
            {
                // it stood still: move the motion not yet drawn up to just before now, so the timeline skips only the still part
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

        /// <summary>Moves playback on by this much real time and gives the pose to draw.</summary>
        public void Draw(float unscaledDeltaTime, out Vector3 position, out Quaternion rotation)
        {
            position = m_RestartPosition;
            rotation = m_RestartRotation;
            if (m_Samples.Count == 0)
            {
                return;
            }
            m_PlaybackTime = Math.Min(m_PlaybackTime + unscaledDeltaTime * m_PlaybackSpeed, m_Samples[m_Samples.Count - 1].Time); // real time, since Time.deltaTime is capped during a hitch; waits for late samples instead of overshooting them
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
    }
}
