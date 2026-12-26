using UnityEngine;

namespace ControllerFusion
{
    // Angular speed limits apply before the free-swing tempo curve.
    [System.Serializable]
    public sealed class VerticalSwingSettings
    {
        [Header("Orbit limits (rad/s)")]
        [Range(2, 8)] public float freeAngularSpeed = 5.65f;
        [Range(2, 8)] public float relayAngularSpeed = 4.85f;

        [Header("Exit velocity (m/s)")]
        [Range(3, 15)] public float relaySpeed = 7.6f;
        [Range(6, 20)] public float freeSpeed = 13.2f;
        [Range(1, 9)] public float freeLift = 6.6f;
        [Range(6, 20)] public float aimedSpeed = 10.8f;
        [Range(1, 9)] public float aimedLift = 3.8f;

        [Tooltip("Seconds before this same pole can be caught again.")]
        [Range(0, 2)] public float recatchDelay = .45f;
    }

    internal readonly struct PoleTuning
    {
        static readonly VerticalSwingSettings Defaults = new VerticalSwingSettings();
        readonly float freeAngularSpeed, relayAngularSpeed, freeSpeed, freeLift, aimedSpeed, aimedLift;
        internal readonly float RelaySpeed, RecatchDelay;

        internal PoleTuning(VerticalSwingSettings s)
        {
            s ??= Defaults;
            freeAngularSpeed = Limit(s.freeAngularSpeed, 2, 8, Defaults.freeAngularSpeed);
            relayAngularSpeed = Limit(s.relayAngularSpeed, 2, 8, Defaults.relayAngularSpeed);
            RelaySpeed = Limit(s.relaySpeed, 3, 15, Defaults.relaySpeed);
            freeSpeed = Limit(s.freeSpeed, 6, 20, Defaults.freeSpeed);
            freeLift = Limit(s.freeLift, 1, 9, Defaults.freeLift);
            aimedSpeed = Limit(s.aimedSpeed, 6, 20, Defaults.aimedSpeed);
            aimedLift = Limit(s.aimedLift, 1, 9, Defaults.aimedLift);
            RecatchDelay = Limit(s.recatchDelay, 0, 2, Defaults.recatchDelay);
        }

        static float Limit(float value, float min, float max, float fallback) =>
            float.IsFinite(value) ? Mathf.Clamp(value, min, max) : fallback;

        internal float MaxSpeed(float radius, bool free) =>
            radius * (free ? freeAngularSpeed : relayAngularSpeed);

        internal Vector3 Launch(Vector3 view, bool free) =>
            view * (free ? freeSpeed : aimedSpeed) + Vector3.up * (free ? freeLift : aimedLift);
    }
}
