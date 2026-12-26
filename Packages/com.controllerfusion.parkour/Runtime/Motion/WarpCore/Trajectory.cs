using System;
using System.Numerics;

namespace ControllerFusion.WarpCore
{
    public readonly struct Pose
    {
        public readonly Vector3 Position;
        public readonly float Yaw;

        public Pose(Vector3 position, float yaw) => (Position, Yaw) = (position, yaw);
        internal bool Valid => float.IsFinite(Position.LengthSquared()) && float.IsFinite(Yaw);

        public static float Arc(float from, float to) =>
            ((to % 360 - from % 360) % 360 + 540) % 360 - 180;

        public static Vector3 Rotate(Vector3 v, float degrees)
        {
            float r = (degrees % 360) * (MathF.PI / 180);
            float c = MathF.Cos(r), s = MathF.Sin(r);
            return new Vector3(v.X * c + v.Z * s, v.Y, v.Z * c - v.X * s);
        }

        public Vector3 Point(Vector3 local) => Position + Rotate(local, Yaw);
        internal Pose Add(Pose delta) => new Pose(Position + delta.Position, Yaw + delta.Yaw);
        public Pose From(Pose origin) => new Pose(Position - origin.Position, Arc(origin.Yaw, Yaw));
    }

    public readonly struct Key
    {
        public readonly float Time;
        public readonly Pose Root;
        public Key(float time, Pose root) => (Time, Root) = (time, root);
    }

    public sealed class Trajectory
    {
        readonly Key[] keys;
        public readonly Pose Start;

        public Trajectory(Pose start, ReadOnlySpan<Key> raw)
        {
            if (!start.Valid || raw.Length < 2 || raw[0].Time != 0 || raw[raw.Length - 1].Time != 1)
                throw new ArgumentException(nameof(raw));
            Start = start;
            keys = new Key[raw.Length];
            bool moved = false;
            for (int i = 0; i < keys.Length; i++)
            {
                Key k = raw[i];
                if (!k.Root.Valid || (i > 0 && !(k.Time - raw[i - 1].Time >= .0001f)))
                    throw new ArgumentException(nameof(raw));
                Pose local = k.Root.From(raw[0].Root);
                Pose world = new Pose(start.Position + Pose.Rotate(local.Position,
                    Pose.Arc(raw[0].Root.Yaw, start.Yaw)), start.Yaw % 360 + local.Yaw);
                if (!world.Valid) throw new ArgumentException(nameof(raw));
                moved |= Vector3.DistanceSquared(world.Position, start.Position) > 1e-8f;
                keys[i] = new Key(k.Time, world);
            }
            if (!moved) throw new ArgumentException(nameof(raw));
        }

        public Pose Sample(float time)
        {
            if (!(time >= 0 && time <= 1)) throw new ArgumentOutOfRangeException(nameof(time));
            int lo = 0, hi = keys.Length - 1;
            while (hi - lo > 1)
            {
                int mid = lo + (hi - lo) / 2;
                if (keys[mid].Time < time) lo = mid;
                else hi = mid;
            }
            Key a = keys[lo], b = keys[hi];
            float u = (time - a.Time) / (b.Time - a.Time);
            return new Pose(Vector3.Lerp(a.Root.Position, b.Root.Position, u),
                a.Root.Yaw + Pose.Arc(a.Root.Yaw, b.Root.Yaw) * u);
        }
    }
}
