using UnityEngine;

namespace ControllerFusion.Samples
{
    internal sealed partial class GroundContact
    {
        private struct LandingStride
        {
            internal FrameCore.Pose previous;
            internal bool fromRun, onBar, fromBar, afterRoll;
            internal float fallTime, descent, ready, elapsed, strength;
            internal float drive, forearm;
        }

        private LandingStride stride;

        // Air preparation follows an ordinary running jump, a long bar flight or the
        // existing pole brace. Never use vertical speed alone to predict a landing.
        internal void ShapeLandingStride(FrameCore.Pose state, MotionSnapshot motion,
            bool clear, bool trick, bool horizontal, bool poleFlight, float gather)
        {
            float dt = Time.deltaTime;
            float speed = motion.PlanarSpeed;
            float down = -motion.VerticalSpeed;
            if (!clear || !(dt > 0 && dt <= .1f) || float.IsNaN(speed) || float.IsInfinity(speed) ||
                float.IsNaN(down) || float.IsInfinity(down) || float.IsNaN(gather))
            {
                stride = default;
                return;
            }

            var prior = stride.previous;
            stride.previous = state;
            bool wasBar = stride.onBar;
            stride.onBar = horizontal;
            if (state == FrameCore.Pose.Jumping)
            {
                if (prior != state)
                    stride.fromRun = prior == FrameCore.Pose.Sprinting || prior == FrameCore.Pose.Running;
                stride.strength = stride.ready = 0;
                return;
            }

            if (state == FrameCore.Pose.Falling)
            {
                if (prior != state)
                {
                    stride.fromRun = stride.fromRun && prior == FrameCore.Pose.Jumping;
                    stride.fromBar = wasBar;
                    stride.fallTime = stride.descent = stride.ready = stride.strength = 0;
                }
                stride.fallTime += dt;
                stride.descent = Mathf.Max(stride.descent, down);
                if (trick || horizontal) { stride.ready = 0; return; }

                float target = 0;
                if (poleFlight && down > 0) target = Mathf.Clamp01(gather);
                else if (stride.fromRun || (stride.fromBar && stride.fallTime > 1f))
                {
                    var torso = (leftArm.position + rightArm.position) * .5f - hips.position;
                    float upright = Mathf.InverseLerp(.45f, .8f, Vector3.Dot(torso.normalized, Vector3.up));
                    target = upright * Mathf.InverseLerp(4, 8, speed) *
                        Mathf.SmoothStep(0, 1, Mathf.InverseLerp(2.1f, 4.1f, down));
                }
                stride.ready = Mathf.MoveTowards(stride.ready, target, dt * 8);
                if (stride.ready <= 0) return;

                // Fold the knees while retaining the sampled ankle positions and orientations.
                ShiftPelvis(-(poleFlight ? .055f : .072f) * stride.ready);
                if (spine) spine.rotation = Quaternion.AngleAxis(6 * stride.ready, root.right) * spine.rotation;
                return;
            }

            if (state != FrameCore.Pose.Running && state != FrameCore.Pose.Sprinting)
            {
                stride.strength = stride.ready = 0;
                return;
            }
            if (prior == FrameCore.Pose.Falling || prior == FrameCore.Pose.Rolling)
            {
                stride.elapsed = 0;
                stride.afterRoll = prior == FrameCore.Pose.Rolling;
                stride.strength = stride.afterRoll ? .55f : Mathf.Lerp(.62f, 1, Mathf.InverseLerp(2, 7, stride.descent));
            }
            if (stride.strength <= 0) return;
            stride.elapsed += dt;
            float t = stride.elapsed;
            var rebound = art.sprint.rebound;
            float end = rebound != null && rebound.length > 0 ? rebound[rebound.length - 1].time : 0;
            const float releaseStart = .105f, releaseDuration = .17f;
            if (t >= Mathf.Max(releaseStart + releaseDuration, end)) { stride.strength = 0; return; }
            float power = stride.strength * Mathf.InverseLerp(2, 7, speed);
            float load = Mathf.SmoothStep(0, 1, t / .095f) *
                Mathf.SmoothStep(1, 0, (t - releaseStart) / releaseDuration);
            float carry = stride.ready * Mathf.SmoothStep(1, 0, t / .12f);
            if (!stride.afterRoll)
            {
                // Cushion already supplies the deep squat. Hand off to it without a second dip.
                float room = Mathf.Max(0, hips.position.y - root.position.y - .70f);
                ShiftPelvis(-Mathf.Min(room, .072f * carry + .025f * load * power));
            }

            // The sprint pass already follows the lead arm. Only shift weight onto
            // the lower foot and let the chest open, then pitch into the next step.
            float support = Mathf.Clamp((right.Foot.position.y - left.Foot.position.y) / .27f, -1, 1);
            if (spine)
            {
                float pitch = 6 * carry + (t < end ? Mathf.Clamp(rebound.Evaluate(t), -15, 15) * power : 0);
                spine.rotation = Quaternion.AngleAxis(6 * support * load * power, root.forward)
                    * Quaternion.AngleAxis(pitch, root.right) * spine.rotation;
            }
        }
    }
}
