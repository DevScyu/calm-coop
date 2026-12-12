using HarmonyLib;
using UnityEngine;

namespace SRMultiplayer.Patches
{
    /// <summary>
    /// A chicken another player owns doesn't run its behaviours here, and the ground check that feeds its
    /// animator is one of them. So its walking, grounded and flapping come from how its synced position
    /// moves, and it pecks now and then while standing still.
    /// </summary>
    [HarmonyPatch(typeof(ChickenRandomMove), "RegistryUpdate")]
    class ChickenRandomMove_RegistryUpdate
    {
        static bool Prefix(ChickenRandomMove __instance)
        {
            if (SlimeEatAuthority.MaySimulate(__instance)) return true;
            var animation = __instance.GetComponent<RemoteChickenAnimation>() ?? __instance.gameObject.AddComponent<RemoteChickenAnimation>();
            animation.Animate(__instance);
            return false;
        }
    }

    class RemoteChickenAnimation : MonoBehaviour
    {
        const float SmoothingSeconds = 0.3f;
        const float WalkSpeed = 0.1f;
        const float AirborneSpeed = 0.5f;

        Vector3 m_LastPosition;
        float m_LastTime = -1f;
        float m_HorizontalSpeed;
        float m_VerticalSpeed;
        float m_PeckChangeTime;
        bool m_Pecking;

        public void Animate(ChickenRandomMove chicken)
        {
            TrackSpeed();
            var grounded = Mathf.Abs(m_VerticalSpeed) < AirborneSpeed;
            var walking = grounded && m_HorizontalSpeed > WalkSpeed;
            var animator = chicken.animator;

            if (animator.GetBool(chicken.animGroundedId) && !grounded)
                chicken.slimeAudio.Play(chicken.flapCue);

            if (Time.time >= m_PeckChangeTime)
            {
                m_Pecking = !m_Pecking && Random.value < 0.6f;
                m_PeckChangeTime = Time.time + Random.Range(1f, 3f);
            }

            animator.SetBool(chicken.animGroundedId, grounded);
            animator.SetBool(chicken.animWalkId, walking);
            animator.SetBool(chicken.animPeckId, grounded && !walking && m_Pecking);
        }

        void TrackSpeed()
        {
            var now = Time.time;
            var position = transform.position;
            if (m_LastTime >= 0f && now > m_LastTime)
            {
                var dt = now - m_LastTime;
                var velocity = (position - m_LastPosition) / dt;
                var blend = Mathf.Min(1f, dt / SmoothingSeconds);
                m_HorizontalSpeed = Mathf.Lerp(m_HorizontalSpeed, new Vector2(velocity.x, velocity.z).magnitude, blend);
                m_VerticalSpeed = Mathf.Lerp(m_VerticalSpeed, velocity.y, blend);
            }
            m_LastPosition = position;
            m_LastTime = now;
        }
    }
}
