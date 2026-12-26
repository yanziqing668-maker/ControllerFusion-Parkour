using System;
using System.Numerics;

namespace ControllerFusion.StrideCore
{
    public enum SupportSide { Unknown, Left, Right }

    public readonly struct Stride
    {
        public readonly SupportSide Support;
        public readonly float Confidence;
        public readonly float Phase; // One cycle per pair of steps, left at 0 and right at 0.5.
        public readonly float StepsPerSecond;

        public Stride(SupportSide support, float confidence, float phase, float stepsPerSecond)
        {
            Support = support;
            Confidence = confidence;
            Phase = phase;
            StepsPerSecond = stepsPerSecond;
        }
    }

    // One instance per character. Positions are ankle centres in metres relative to the floor.
    public sealed class StrideEstimator
    {
        private readonly float contactHeight;
        private Vector3 previousLeft, previousRight;
        private bool sampled, initialized;
        private SupportSide last;
        private double elapsed, weakTime, phase, rate, correction;

        public StrideEstimator(float contactHeight = 0.20f)
        {
            if (!float.IsFinite(contactHeight) || contactHeight <= 0)
                throw new ArgumentOutOfRangeException(nameof(contactHeight));
            this.contactHeight = contactHeight;
        }

        public void Reset()
        {
            sampled = initialized = false;
            last = SupportSide.Unknown;
            elapsed = weakTime = phase = rate = correction = 0;
        }

        public Stride Update(float dt, Vector3 left, Vector3 right, float speed, bool grounded, bool reset = false)
        {
            if (reset || !float.IsFinite(dt) || dt <= 0 || dt > 0.20f ||
                !float.IsFinite(speed) || speed < 0 || !Finite(left) || !Finite(right) ||
                (sampled && (Jumped(left, previousLeft, dt) || Jumped(right, previousRight, dt))))
            {
                Reset();
                return default;
            }

            sampled = true;
            previousLeft = left;
            previousRight = right;
            elapsed += dt;
            float low = Math.Min(left.Y, right.Y);
            if (!grounded || speed < 0.25f)
                return Suspend();

            float gap = right.Y - left.Y;
            float confidence = Math.Clamp((Math.Abs(gap) - 0.008f) / 0.055f, 0, 1)
                * Math.Clamp((contactHeight - low) / 0.04f, 0, 1)
                * Math.Clamp((speed - 0.25f) / 0.5f, 0, 1);
            weakTime = confidence < 0.2f ? weakTime + dt : 0;
            if (weakTime > 0.16) return Suspend();

            SupportSide side = gap > 0 ? SupportSide.Left : SupportSide.Right;
            if (last != SupportSide.Unknown && elapsed > 1.1)
            {
                // A frozen pose cannot establish a new step on the same foot.
                rate = correction = 0;
                if (confidence < 0.2f || side == last) return Snapshot(SupportSide.Unknown, 0);
                last = SupportSide.Unknown;
            }

            // Coast through brief flight/double support. Pay down phase error gradually,
            // bounding the correction so that advancing time never runs the cycle backwards.
            double advance = dt * rate * 0.5;
            double adjust = Math.Clamp(correction, -advance * 0.5, advance * 0.5);
            correction -= adjust;
            phase = Wrap(phase + advance + adjust);
            if (confidence < 0.2f || (side != last && last != SupportSide.Unknown && elapsed < 0.12))
                return Snapshot(SupportSide.Unknown, 0);

            if (side != last)
            {
                double anchor = side == SupportSide.Left ? 0 : 0.5;
                if (!initialized)
                {
                    phase = anchor;
                    initialized = true;
                }
                if (last == SupportSide.Unknown)
                    rate = Math.Clamp(1.2 + speed * 0.4, 1.25, 4.5);
                else
                    rate += 0.55 * (Math.Clamp(1 / elapsed, 1, 6) - rate);

                correction = Wrap(anchor - phase + 0.5) - 0.5;
                last = side;
                elapsed = 0;
            }
            return Snapshot(side, confidence);
        }

        private Stride Suspend()
        {
            last = SupportSide.Unknown;
            rate = correction = elapsed = weakTime = 0;
            return Snapshot(SupportSide.Unknown, 0);
        }

        private Stride Snapshot(SupportSide side, float confidence)
        {
            float normalized = (float)phase;
            return new Stride(side, confidence, normalized >= 1 ? 0 : normalized, (float)rate);
        }

        private static double Wrap(double value) => value - Math.Floor(value);
        private static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
        private static bool Jumped(Vector3 a, Vector3 b, float dt) =>
            Vector3.Distance(a, b) > 0.65f + 14 * dt;
    }
}
