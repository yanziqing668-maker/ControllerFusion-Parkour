using System;
using System.Numerics;

namespace ControllerFusion.WarpCore
{
    [Flags]
    public enum Axis { X = 1, Y = 2, Z = 4, Yaw = 8, All = 15 }
    public enum Phase { Approach, Support, Cross, Release }
    public readonly struct Window
    {
        public readonly float End, Distance, Degrees;
        public readonly Axis Axes;
        public readonly Vector3 Tangent;

        public Window(float end, Axis axes, float distance, float degrees, Vector3 tangent = default)
        {
            End = end;
            Axes = axes;
            Distance = distance;
            Degrees = degrees;
            Tangent = tangent;
        }

        internal bool Allows(Pose delta) => delta.Valid && delta.Position.Length() <= Distance &&
            MathF.Abs(delta.Yaw) <= Degrees;
        internal Vector3 Filter(Vector3 v) => new Vector3((Axes & Axis.X) != 0 ? v.X : 0,
            (Axes & Axis.Y) != 0 ? v.Y : 0, (Axes & Axis.Z) != 0 ? v.Z : 0);
    }

    public readonly struct Target
    {
        public readonly long Id;
        public readonly Vector3 Edge, Normal;
        public readonly Pose Standing;

        public Target(long id, Vector3 edge, Vector3 normal, Pose standing) =>
            (Id, Edge, Normal, Standing) = (id, edge, normal, standing);

        internal bool Valid => Id > 0 && float.IsFinite(Edge.LengthSquared()) && Standing.Valid &&
            MathF.Abs(Normal.LengthSquared() - 1) < .001f;

        internal bool Matches(Target other) => Id == other.Id && Edge == other.Edge &&
            Normal == other.Normal && Standing.Position == other.Standing.Position && Standing.Yaw == other.Standing.Yaw;
    }

    public sealed class Plan
    {
        public readonly Trajectory Raw;
        public readonly Target Goal;
        readonly Window[] windows;
        readonly Pose[] offsets = new Pose[5];

        // The authored local hand or foot point must meet the edge at the chosen boundary.
        public Plan(Trajectory raw, Target goal, Vector3 localPoint, Phase contact, ReadOnlySpan<Window> phases)
        {
            if (raw == null || !goal.Valid || (uint)contact > 2 || phases.Length != 4 ||
                phases[3].End != 1 || !float.IsFinite(localPoint.LengthSquared()))
                throw new ArgumentException(nameof(phases));
            Raw = raw;
            Goal = goal;
            windows = phases.ToArray();
            float begin = 0;
            Pose end = goal.Standing.From(raw.Sample(1));
            float touch = phases[(int)contact].End;
            if (!(touch >= .0001f && 1 - touch >= .00009f)) throw new ArgumentException(nameof(contact));
            for (int i = 0; i < 4; i++)
            {
                Window w = phases[i];
                float length = w.End - begin;
                if (!(length >= .0001f) || (uint)w.Axes > 15 || !(w.Distance >= 0 && w.Degrees >= 0) ||
                    !float.IsFinite(w.Distance + w.Degrees) || !float.IsFinite(w.Tangent.LengthSquared()))
                    throw new ArgumentException(nameof(phases));

                Pose source = raw.Sample(w.End);
                Vector3 desired = i <= (int)contact
                    ? goal.Edge - Pose.Rotate(localPoint, goal.Standing.Yaw) - raw.Sample(touch).Position
                    : end.Position;
                float angle = i <= (int)contact ? Pose.Arc(raw.Sample(touch).Yaw, goal.Standing.Yaw) : end.Yaw;
                Pose prev = offsets[i];
                float share = i <= (int)contact ? length / (touch - begin) : length / (1 - begin);
                Pose delta = new Pose(w.Filter(desired - prev.Position) * share,
                    (w.Axes & Axis.Yaw) != 0 ? Pose.Arc(prev.Yaw, angle) * share : 0);
                // Conservative bound for h10(u) = u(1-u)^2.
                if (!w.Allows(delta) || delta.Position.Length() + w.Filter(w.Tangent).Length() * length * (4f / 27) > w.Distance)
                    throw new ArgumentException("Correction exceeds window limits");
                offsets[i + 1] = prev.Add(delta);
                Pose result = source.Add(offsets[i + 1]);
                if (!result.Valid || (i == (int)contact && !(Vector3.Distance(result.Point(localPoint), goal.Edge) <= .001f)) ||
                    (i == 3 && (!(Vector3.Distance(result.Position, goal.Standing.Position) <= .001f) ||
                        MathF.Abs(Pose.Arc(result.Yaw, goal.Standing.Yaw)) > .01f)))
                    throw new ArgumentException("Unreachable constraint");
                begin = w.End;
            }
        }

        internal float Boundary(float time)
        {
            for (int i = 0; i < 4; i++) if (time < windows[i].End) return windows[i].End;
            return 1;
        }

        public Pose Sample(float time)
        {
            Pose raw = Raw.Sample(time);
            int i = 0;
            while (time > windows[i].End) i++;
            Window w = windows[i];
            float begin = i == 0 ? 0 : windows[i - 1].End;
            float length = w.End - begin;
            float u = (time - begin) / length;
            float smooth = u * u * (3 - 2 * u);
            Vector3 tangent = w.Filter(w.Tangent) * (length * u * (1 - u) * (1 - u));
            return raw.Add(new Pose(Vector3.Lerp(offsets[i].Position, offsets[i + 1].Position, smooth) + tangent,
                offsets[i].Yaw + (offsets[i + 1].Yaw - offsets[i].Yaw) * smooth));
        }
    }
}
