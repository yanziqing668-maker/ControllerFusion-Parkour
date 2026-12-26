using System;
using System.Numerics;
using System.Threading;

namespace GripCore
{
    public enum Release { None, Manual, Angle, Timeout }

    public struct ArcSettings
    {
        public float Retention, MinSpeed, MaxSpeed;
        public double HorizontalExit, PoleTravel, MaxSeconds;

        public static ArcSettings Default => new ArcSettings
        {
            Retention = .83f, MinSpeed = 5, MaxSpeed = 8,
            HorizontalExit = .56, PoleTravel = Math.PI / 2, MaxSeconds = .8
        };
    }

    public struct Pose
    {
        public Vector3 Root { get; internal set; }
        public Vector3 Velocity { get; internal set; }
        public double Angle { get; internal set; }
        public double RemainingAngle { get; internal set; }
        public double Elapsed { get; internal set; }
        public double RemainingSeconds { get; internal set; }
        public Release Exit { get; internal set; }
    }

    public readonly struct Proposal
    {
        internal readonly long Version;
        public readonly Pose Next;
        public readonly double UsedSeconds, UnusedSeconds;

        internal Proposal(long version, Pose next, double used, double unused)
        {
            Version = version;
            Next = next;
            UsedSeconds = used;
            UnusedSeconds = unused;
        }
    }

    public struct Swing
    {
        private static long sequence;
        private long version;
        private Candidate grip;
        private double travel, duration, omega;
        private Release limit;
        public float Speed { get; private set; }
        public Pose Current { get; private set; }

        public static bool TryStart(in Candidate grip, in ArcSettings settings, out Swing swing)
        {
            swing = default;
            if (grip.Reason != Rejection.None ||
                !(settings.Retention > 0 && settings.Retention <= 1 &&
                  settings.MinSpeed > 0 && settings.MaxSpeed >= settings.MinSpeed &&
                  float.IsFinite(settings.MaxSpeed) && settings.MaxSeconds > 0 &&
                  double.IsFinite(settings.MaxSeconds))) return false;

            double travel = grip.Kind == BarKind.Vertical
                ? settings.PoleTravel : settings.HorizontalExit - grip.EntryAngle;
            if (!(travel > 0 && double.IsFinite(travel))) return false;

            // The low-speed floor must never add relative entry energy.
            float incoming = grip.IncomingSpeed;
            float speed = MathF.Min(incoming, Math.Clamp(incoming * settings.Retention,
                                                         settings.MinSpeed, settings.MaxSpeed));
            double omega = (double)speed / grip.Radius;
            double toAngle = travel / omega;
            double duration = Math.Min(toAngle, settings.MaxSeconds);
            if (!(duration > 0 && double.IsFinite(toAngle))) return false;

            var start = new Swing
            {
                grip = grip, travel = travel, Speed = speed, omega = omega, duration = duration,
                limit = toAngle <= settings.MaxSeconds ? Release.Angle : Release.Timeout
            };
            start.Current = start.At(0, Release.None);
            if (!Valid(start.Current) || !Valid(start.At(duration, start.limit))) return false;
            start.version = Interlocked.Increment(ref sequence);
            swing = start;
            return true;
        }

        private static bool Valid(in Pose pose) =>
            Selection.Finite(pose.Root) && Selection.Finite(pose.Velocity) && double.IsFinite(pose.Angle);

        // Evaluate from the original basis, including a translating support.
        private readonly Pose At(double elapsed, Release exit)
        {
            double arc = exit == Release.Angle ? travel : Math.Min(travel, omega * elapsed);
            float cos = (float)Math.Cos(arc);
            float sin = (float)Math.Sin(arc);
            return new Pose
            {
                Root = grip.Pivot + grip.Drift * (float)elapsed +
                       grip.Radius * (cos * grip.Radial + sin * grip.Tangent),
                Velocity = grip.Drift + Speed * (cos * grip.Tangent - sin * grip.Radial),
                Angle = grip.EntryAngle + grip.Sign * arc,
                RemainingAngle = travel - arc,
                Elapsed = elapsed,
                RemainingSeconds = duration - elapsed,
                Exit = exit
            };
        }

        public readonly bool TryPropose(double seconds, bool held, out Proposal proposal)
        {
            proposal = default;
            if (version == 0 || Current.Exit != Release.None ||
                !double.IsFinite(seconds) || seconds <= 0) return false;

            double end = held ? Math.Min(duration, Current.Elapsed + seconds) : Current.Elapsed;
            if (held && end <= Current.Elapsed) return false;
            var reason = !held ? Release.Manual : end >= duration ? limit : Release.None;
            Pose next = At(end, reason);
            if (!Valid(next)) return false;
            double used = Math.Min(seconds, end - Current.Elapsed);
            proposal = new Proposal(version, next, used, seconds - used);
            return true;
        }

        public bool Commit(in Proposal proposal, bool accepted)
        {
            if (!accepted || version == 0 || proposal.Version != version || Current.Exit != Release.None)
                return false;
            Current = proposal.Next;
            version = Interlocked.Increment(ref sequence);
            return true;
        }
    }
}
