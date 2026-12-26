using System;
using System.Numerics;

namespace GripCore
{
    public enum BarKind { Horizontal, Vertical }
    public enum Hand { Either, Left, Right }
    public enum Rejection
    {
        Unset, None, Invalid, Locked, ShortSegment, Orientation, NearAxis,
        EndClearance, Speed, Descent, Incidence, Lead, Height, Radius
    }

    // Keep one latch per actor and bar. Leaving the detection volume is mandatory.
    public struct GripLock
    {
        private double until;
        private bool inside;

        public void Catch() => (inside, until) = (true, double.PositiveInfinity);
        public void Release(double now, double cooldown)
        {
            if (!double.IsFinite(now) || !double.IsFinite(cooldown) || cooldown < 0)
                throw new ArgumentOutOfRangeException();
            (inside, until) = (true, now + cooldown);
        }
        public void Exit() => inside = false;
        public bool Blocks(double now) => inside || now < until;
    }

    public struct Bar
    {
        public int Id;
        public BarKind Kind;
        public Vector3 A, B, Velocity;
        public GripLock Lock;
    }

    public struct Approach
    {
        public Vector3 Root, Velocity, Up;
        public Hand Preferred;
        public double Now;
    }

    public struct Reach
    {
        public float HalfSpan, Safety, AxisTolerance, MinPlanar, MinVertical, MinCos;
        public float MinLead, MaxLead, MinHeight, MinRadius, MaxRadius, PoleGripHeight;

        public static Reach Default(BarKind kind)
        {
            bool pole = kind == BarKind.Vertical;
            return new Reach
            {
                HalfSpan = .22f, Safety = .10f, AxisTolerance = .01f,
                MinPlanar = 5, MinVertical = -4, MinCos = .88f,
                MinLead = .48f, MaxLead = .93f, MinHeight = 1.28f,
                MinRadius = pole ? .45f : 1.58f, MaxRadius = pole ? 1.1f : 1.96f,
                PoleGripHeight = 1.3f
            };
        }

        internal bool Valid =>
            HalfSpan > 0 && Safety >= 0 && AxisTolerance >= 0 && AxisTolerance < 1 &&
            MinPlanar > 0 && float.IsFinite(MinVertical) && MinCos > 0 && MinCos <= 1 &&
            MinLead >= 0 && MaxLead >= MinLead && MinHeight > 0 &&
            MinRadius > 0 && MaxRadius >= MinRadius && PoleGripHeight >= 0 &&
            float.IsFinite(HalfSpan + Safety + MinPlanar + MaxLead + MinHeight + MaxRadius + PoleGripHeight);
    }

    public struct Candidate : IComparable<Candidate>
    {
        public int Id { get; internal set; }
        public BarKind Kind { get; internal set; }
        public Rejection Reason { get; internal set; }
        public Hand Primary { get; internal set; }
        public bool Preferred { get; internal set; }
        public Vector3 Pivot { get; internal set; }
        public Vector3 Left { get; internal set; }
        public Vector3 Right { get; internal set; }
        public float Projection { get; internal set; }
        public float GripProjection { get; internal set; }
        public float Clearance { get; internal set; }
        public float Radius { get; internal set; }
        public float IncidenceCos { get; internal set; }
        public float EntryAngle { get; internal set; }
        public float IncomingSpeed { get; internal set; }
        internal Vector3 Radial, Tangent, Drift;
        internal int Sign;

        public readonly int CompareTo(Candidate other)
        {
            int order = (other.Reason == Rejection.None).CompareTo(Reason == Rejection.None);
            if (order == 0) order = other.Preferred.CompareTo(Preferred);
            if (order == 0) order = other.IncidenceCos.CompareTo(IncidenceCos);
            if (order == 0) order = other.Clearance.CompareTo(Clearance);
            return order == 0 ? Id.CompareTo(other.Id) : order;
        }
    }

    public static class Selection
    {
        private const float Epsilon = 1e-5f;

        internal static bool Finite(Vector3 v) => float.IsFinite(v.LengthSquared());

        public static Candidate Evaluate(in Bar bar, in Approach input, in Reach reach)
        {
            var c = new Candidate { Id = bar.Id, Kind = bar.Kind, Drift = bar.Velocity };
            Candidate Reject(Rejection reason)
            {
                c.Reason = reason;
                return c;
            }

            Vector3 span = bar.B - bar.A;
            Vector3 v = input.Velocity - bar.Velocity;
            Vector3 offset = input.Root - bar.A;
            if (!reach.Valid || !Finite(span) || !Finite(offset) || !Finite(v) ||
                !Finite(input.Up) || !Finite(bar.Velocity) || input.Up.Length() < Epsilon ||
                !double.IsFinite(input.Now) || input.Now < 0 || (uint)input.Preferred > 2 ||
                (uint)bar.Kind > 1) return Reject(Rejection.Invalid);
            if (bar.Lock.Blocks(input.Now)) return Reject(Rejection.Locked);

            float length = span.Length();
            if (length < Epsilon) return Reject(Rejection.ShortSegment);
            Vector3 axis = span / length;
            Vector3 up = Vector3.Normalize(input.Up);
            bool pole = bar.Kind == BarKind.Vertical;
            float alignment = Vector3.Dot(axis, up);
            if ((pole ? Vector3.Cross(axis, up).Length() : MathF.Abs(alignment)) > reach.AxisTolerance)
                return Reject(Rejection.Orientation);

            c.Projection = Vector3.Dot(offset, axis);
            c.Pivot = bar.A + c.Projection * axis;
            Vector3 radial = offset - c.Projection * axis;
            c.Radius = radial.Length();
            if (c.Radius < Epsilon) return Reject(Rejection.NearAxis);
            c.Radial = radial / c.Radius;
            float top = alignment < 0 ? -1 : 1;
            c.GripProjection = c.Projection + (pole ? top * reach.PoleGripHeight : 0);
            c.Clearance = MathF.Min(c.GripProjection, length - c.GripProjection)
                          - reach.HalfSpan - reach.Safety;
            if (c.Clearance < 0) return Reject(Rejection.EndClearance);

            float rise = Vector3.Dot(v, up);
            float planar = (v - rise * up).Length();
            if (planar < reach.MinPlanar) return Reject(Rejection.Speed);
            if (rise < reach.MinVertical) return Reject(Rejection.Descent);

            // Positive tangent around the upward pole, or the bar's A -> B forward.
            Vector3 normal = pole ? top * axis : Vector3.Normalize(up - alignment * axis);
            Vector3 positive = pole ? Vector3.Cross(normal, c.Radial) : Vector3.Cross(axis, normal);
            float along = Vector3.Dot(v, positive);
            c.Sign = along < 0 ? -1 : 1;
            c.IncomingSpeed = MathF.Abs(along);
            c.IncidenceCos = MathF.Min(1, MathF.Abs(Vector3.Dot(v - rise * up, positive)) / planar);
            if (c.IncidenceCos < reach.MinCos || c.IncomingSpeed < Epsilon)
                return Reject(Rejection.Incidence);

            Vector3 right;
            if (pole)
            {
                c.Tangent = positive * c.Sign;
                c.Primary = c.Sign > 0 ? Hand.Right : Hand.Left;
                right = normal * c.Sign;
            }
            else
            {
                Vector3 forward = positive * c.Sign;
                float lead = -Vector3.Dot(radial, forward);
                float height = -Vector3.Dot(radial, normal);
                if (lead < reach.MinLead || lead > reach.MaxLead) return Reject(Rejection.Lead);
                if (height < reach.MinHeight) return Reject(Rejection.Height);
                c.EntryAngle = -MathF.Atan2(lead, height);
                c.Tangent = (height * forward - lead * normal) / c.Radius;
                c.Primary = input.Preferred;
                right = axis * c.Sign;
                c.Sign = 1; // Horizontal angles are measured in the direction of travel.
            }
            if (c.Radius < reach.MinRadius || c.Radius > reach.MaxRadius)
                return Reject(Rejection.Radius);
            Vector3 center = bar.A + axis * c.GripProjection;
            c.Left = center - reach.HalfSpan * right;
            c.Right = center + reach.HalfSpan * right;
            c.Preferred = input.Preferred == Hand.Either || input.Preferred == c.Primary;
            c.Reason = Rejection.None;
            return c;
        }

        // Small caller-owned overlap buffer. Equal keys retain input order.
        public static int Rank(Span<Candidate> candidates)
        {
            int accepted = 0;
            for (int i = 0; i < candidates.Length; ++i)
            {
                var item = candidates[i];
                if (item.Reason == Rejection.None) ++accepted;
                int j = i;
                while (j > 0 && item.CompareTo(candidates[j - 1]) < 0)
                {
                    candidates[j] = candidates[j - 1];
                    --j;
                }
                candidates[j] = item;
            }
            return accepted;
        }
    }
}
