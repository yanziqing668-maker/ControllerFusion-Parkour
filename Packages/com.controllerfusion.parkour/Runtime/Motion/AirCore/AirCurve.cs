using System;

namespace ControllerFusion.AirCore
{
    public readonly struct AirMarker
    {
        public readonly float Seconds, Frame, FramesPerSecond;
        public AirMarker(float seconds, float frame, float framesPerSecond)
        {
            Seconds = seconds;
            Frame = frame;
            FramesPerSecond = framesPerSecond;
        }
    }

    // Immutable, shared between actors. Source frames are zero based.
    public sealed class AirCurve
    {
        public static readonly AirCurve Front = new AirCurve(new AirMarker[] {
            new AirMarker(0, 0, 30), new AirMarker(.40f, 10, 22),
            new AirMarker(.78f, 20, 19), new AirMarker(.98f, 22, 0) });
        public static readonly AirCurve Side = new AirCurve(new AirMarker[] {
            new AirMarker(0, 0, 27), new AirMarker(.26f, 7, 19), new AirMarker(.37f, 9, 20),
            new AirMarker(.55f, 16, 27), new AirMarker(.815f, 20.5f, 15), new AirMarker(.98f, 22, 0) });

        private readonly AirMarker[] keys;
        private readonly double[] slopes;
        public float Duration => keys[keys.Length - 1].Seconds;

        public static bool TryCreate(ReadOnlySpan<AirMarker> markers, out AirCurve curve)
        {
            curve = null;
            if (markers.Length < 2 || markers[0].Seconds != 0) return false;
            for (int i = 0; i < markers.Length; ++i)
            {
                var k = markers[i];
                if (!float.IsFinite(k.Seconds) || !float.IsFinite(k.Frame) || k.Frame < 0 ||
                    !float.IsFinite(k.FramesPerSecond) || k.FramesPerSecond < 0 ||
                    (i > 0 && (k.Seconds <= markers[i - 1].Seconds || k.Frame < markers[i - 1].Frame)))
                    return false;
            }
            if (markers[markers.Length - 1].Frame == markers[0].Frame) return false;
            curve = new AirCurve(markers.ToArray());
            return true;
        }

        private AirCurve(AirMarker[] markers)
        {
            keys = markers;
            slopes = new double[keys.Length];
            for (int i = 0; i < keys.Length; ++i)
            {
                slopes[i] = keys[i].FramesPerSecond;
                if (i == 0) continue;
                // Bound both normalized derivatives in [0,3]. Flats force zero on both ends.
                double limit = 3 * ((double)keys[i].Frame - keys[i - 1].Frame) /
                               ((double)keys[i].Seconds - keys[i - 1].Seconds);
                slopes[i - 1] = Math.Min(slopes[i - 1], limit);
                slopes[i] = Math.Min(slopes[i], limit);
            }
        }

        public double Evaluate(double seconds)
        {
            if (!(seconds > 0)) return keys[0].Frame;
            if (seconds >= Duration) return keys[keys.Length - 1].Frame;
            int i = 1;
            while (keys[i].Seconds < seconds) ++i;
            var a = keys[i - 1];
            var b = keys[i];
            double span = (double)b.Seconds - a.Seconds;
            double u = (seconds - a.Seconds) / span;
            double value = a.Frame + (b.Frame - (double)a.Frame) * u * u * (3 - 2 * u) +
                span * u * (1 - u) * ((1 - u) * slopes[i - 1] - u * slopes[i]);
            return Math.Clamp(value, a.Frame, b.Frame);
        }
    }

    public sealed class AirClock
    {
        private readonly AirCurve curve;
        private readonly float maxRate, maxSourceFps;
        public double Seconds { get; private set; }
        public double Frame { get; private set; }

        public AirClock(AirCurve curve, float maxRate = 2, float maxSourceFps = 60)
        {
            this.curve = curve ?? throw new ArgumentNullException(nameof(curve));
            if (!float.IsFinite(maxRate) || maxRate < 1) throw new ArgumentOutOfRangeException(nameof(maxRate));
            if (!float.IsFinite(maxSourceFps) || maxSourceFps <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxSourceFps));
            this.maxRate = maxRate;
            this.maxSourceFps = maxSourceFps;
            Reset();
        }

        public void Reset()
        {
            Seconds = 0;
            Frame = curve.Evaluate(0);
        }

        // ETA is a current estimate at the start of the step, never a landing signal.
        public double Advance(float dt, float? secondsToContact = null)
        {
            if (!float.IsFinite(dt) || dt <= 0 || Seconds >= curve.Duration) return Frame;
            double rate = 1;
            if (secondsToContact is float eta && float.IsFinite(eta) && eta >= 0)
                rate = eta == 0 ? maxRate : Math.Clamp((curve.Duration - Seconds) / eta, .5, maxRate);

            double next = Math.Min(curve.Duration, Seconds + dt * rate);
            double limit = Frame + (double)maxSourceFps * dt;
            if (curve.Evaluate(next) > limit)
            {
                // Keep the clock on the curve when the source speed cap binds.
                double low = Seconds, high = next;
                for (int i = 0; i < 28; ++i)
                {
                    double mid = (low + high) * .5;
                    if (curve.Evaluate(mid) <= limit) low = mid;
                    else high = mid;
                }
                next = low;
            }
            Seconds = next;
            Frame = Math.Max(Frame, curve.Evaluate(next));
            return Frame;
        }
    }
}
