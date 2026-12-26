using System;

namespace ControllerFusion.Samples
{
    public sealed class ChallengeGhost
    {
        public const int Rate = 20;
        public const int MaxSeconds = 600;
        internal const int MaxFrames = Rate * MaxSeconds + 1;

        public readonly struct Pose
        {
            public readonly double X, Y, Z, Yaw;

            internal Pose(double x, double y, double z, double yaw)
            {
                X = x;
                Y = y;
                Z = z;
                Yaw = yaw;
            }

            internal static double Wrap(double angle)
            {
                double value = angle % 360;
                if (value < 0) value += 360;
                return value == 360 ? 0 : value;
            }

            internal Pose To(Pose b, double t)
            {
                if (t <= 0) return this;
                if (t >= 1) return b;
                double delta = b.Yaw - Yaw;
                if (delta > 180) delta -= 360;
                if (delta < -180) delta += 360;
                return new Pose(X + (b.X - X) * t, Y + (b.Y - Y) * t,
                    Z + (b.Z - Z) * t, Wrap(Yaw + delta * t));
            }
        }

        private readonly Pose[] frames;
        public string CourseId { get; }
        public int CourseRevision { get; }
        public double TotalSeconds { get; }
        public int FrameCount => frames.Length;
        internal Pose Frame(int index) => frames[index];

        internal ChallengeGhost(ChallengeRecord record, ReadOnlySpan<Pose> poses)
        {
            CourseId = record.CourseId;
            CourseRevision = record.CourseRevision;
            TotalSeconds = record.TotalSeconds;
            frames = poses.ToArray();
        }

        // Correct multiplication rounding at a tick boundary.
        internal static int Tick(double seconds)
        {
            int i = (int)(seconds * Rate);
            if (i / (double)Rate > seconds) return i - 1;
            return (i + 1) / (double)Rate <= seconds ? i + 1 : i;
        }

        public Pose Sample(double seconds)
        {
            if (!double.IsFinite(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
            if (seconds <= 0) return frames[0];
            if (seconds >= TotalSeconds) return frames[FrameCount - 1];
            int i = Tick(seconds);
            double start = i / (double)Rate;
            double end = i + 1 == FrameCount - 1 ? TotalSeconds : (i + 1) / (double)Rate;
            return frames[i].To(frames[i + 1], (seconds - start) / (end - start));
        }
    }
}
