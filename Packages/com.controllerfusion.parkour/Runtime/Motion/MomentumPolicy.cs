using System;

namespace ControllerFusion
{
    // Scalar policy only. Callers project velocity onto the intended travel axis first.
    [Serializable]
    public sealed class MomentumPolicy
    {
        public float carryJumpWindow = .16f, traversalWindow = .22f, wallJumpWindow = .22f;
        public float jumpRetention = .8f, jumpLimit = 7.5f;
        public float wallMin = 4.5f, wallLimit = 7.5f, kickRetention = .8f;
        public float airAcceleration = 6f;
        public float vaultLimit = 8.6f, vaultRetention = 1f, mantleLimit = 6.5f;
        public float slideRetention = .71f, slideSeconds = .83f;
        public float rollLimit = 9.5f, rollCompression = .52f;

        private static float Clamp01(float value) => Math.Max(0f, Math.Min(1f, value));
        private static float Ease(float value)
        {
            float t = Clamp01(value);
            return t * t * (3f - 2f * t);
        }

        private static float Excess(float baseline, float forward, float limit, float retention) =>
            baseline + Clamp01(retention) * Math.Max(0f, Math.Min(forward, limit) - baseline);

        public float Jump(float baseline, float forward) => Excess(baseline, forward, jumpLimit, jumpRetention);
        public float Kick(float baseline, float along) => Excess(baseline, along, wallLimit, kickRetention);
        public float WallRun(float along) => Math.Max(0, Math.Min(wallLimit, Math.Max(wallMin, along)));
        public float Vault(float entry, float alignment, bool sprint, bool walk)
        {
            float limit = sprint ? vaultLimit : walk ? 1.8f : 5f;
            float speed = entry * (sprint ? Clamp01(vaultRetention) : 1f);
            return Math.Max(0, Math.Min(limit, speed)) * Clamp01(alignment);
        }
        public float Mantle(float forward) => Math.Max(0, Math.Min(forward, mantleLimit));
        public float SlideDuration => Math.Max(.3f, slideSeconds);
        public float Slide(float entry, float seconds) =>
            Math.Max(0, entry) * (1 - (1 - Clamp01(slideRetention)) * Ease(seconds / SlideDuration));

        public float Roll(float entry, float normal, float seconds)
        {
            if (normal <= 0 || entry <= normal) return normal;
            float load = Ease(seconds / .28f) * (1 - Ease((seconds - .46f) / .48f));
            float speed = Math.Max(normal, Math.Min(entry, rollLimit));
            return speed + (normal - speed) * Clamp01(rollCompression) * load;
        }
    }
}
