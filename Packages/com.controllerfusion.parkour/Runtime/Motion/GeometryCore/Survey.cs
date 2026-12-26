using System;
using System.Numerics;

namespace ControllerFusion.GeometryCore
{
    public enum Shape { Unknown, ThinWall, Window, Gap, Platform }
    public enum Candidate { None, Vault, SideJump, Jump, Climb }
    public enum Reason { Ready, Missing, Expired, Invalid, Inconclusive, Angle, Thickness,
        Side, Ceiling, Support, RelativeSpeed }
    public enum Probe { Face, Top, Back, Pit, Far, Lintel, Head, Left, Right,
        Center, Ahead, Behind, Port, Starboard, Count }

    public readonly struct Ray
    {
        public readonly Probe Kind;
        public readonly Vector3 Origin, Direction;
        public readonly float Length;
        internal Ray(Probe kind, Vector3 origin, Vector3 direction, float length)
        {
            Kind = kind;
            Origin = origin;
            Direction = direction;
            Length = length;
        }
    }

    public readonly struct Sample
    {
        public readonly bool Known, Hit;
        public readonly float Distance, NormalDot;
        public readonly double Time;

        // NormalDot is the dot product with the reverse ray.
        public Sample(double time, bool hit, float distance=0, float normalDot=1)
        {
            Known = true;
            Time = time;
            Hit = hit;
            Distance = distance;
            NormalDot = normalDot;
        }
    }

    public struct Scene
    {
        public double Now;
        public Vector3 Velocity, PlatformVelocity, Landing;

        public static Vector3 Local(Vector3 world, Vector3 origin, Quaternion rotation) =>
            Vector3.Transform(world-origin,Quaternion.Inverse(rotation));
    }

    public struct Finding
    {
        public Shape Shape;
        public Candidate Action;
        public Reason Reason;
        public Ray? Next;
        public float? Thickness, Height, LeftMargin, RightMargin, HeadMargin, SupportMargin;
    }

    public static class Survey
    {
        // Local origin at leading edge on approach floor. +Z crosses the feature.
        public static Ray Request(Probe kind, Vector3 landing)
        {
            Vector3 x = Vector3.UnitX, y = Vector3.UnitY, z = Vector3.UnitZ;
            Vector3 above = landing+y*.5f;
            return kind switch
            {
                Probe.Face => new Ray(kind,.25f*y-z,z,1.2f),
                Probe.Top => new Ray(kind,2.5f*y+.05f*z,-y,2.5f),
                Probe.Back => new Ray(kind,.25f*y+5*z,-z,5),
                Probe.Pit => new Ray(kind,.2f*y+.1f*z,-y,.7f),
                Probe.Far => new Ray(kind,-.25f*y,z,5),
                Probe.Lintel => new Ray(kind,1.05f*y+.05f*z,y,3),
                Probe.Head => new Ray(kind,landing+.05f*y,y,4),
                Probe.Left => new Ray(kind,1.3f*y-.05f*z,-x,2),
                Probe.Right => new Ray(kind,1.3f*y-.05f*z,x,2),
                Probe.Center => new Ray(kind,above,-y,1),
                Probe.Ahead => new Ray(kind,above+.5f*z,-y,1),
                Probe.Behind => new Ray(kind,above-.5f*z,-y,1),
                Probe.Port => new Ray(kind,above-.35f*x,-y,1),
                Probe.Starboard => new Ray(kind,above+.35f*x,-y,1),
                _ => throw new ArgumentOutOfRangeException(nameof(kind))
            };
        }

        static bool Read(Probe k, in Scene s, ReadOnlySpan<Sample> hits, ref Finding f, out Sample hit)
        {
            var ray = Request(k,s.Landing);
            hit = hits[(int)k];
            if (!hit.Known) f.Reason = Reason.Missing;
            else if (!double.IsFinite(hit.Time) || hit.Time < 0 || hit.Time > s.Now ||
                !(hit.Distance >= 0 && hit.Distance <= ray.Length) ||
                !(hit.NormalDot >= -1 && hit.NormalDot <= 1)) f.Reason = Reason.Invalid;
            else if (s.Now-hit.Time > .1+1e-9) f.Reason = Reason.Expired;
            else return true;
            f.Next = ray;
            return false;
        }

        public static Finding Evaluate(in Scene s, ReadOnlySpan<Sample> hits)
        {
            var f = new Finding { Reason=Reason.Invalid };
            if (hits.Length < (int)Probe.Count || !double.IsFinite(s.Now) || s.Now < 0 ||
                !float.IsFinite(s.Landing.LengthSquared()) || s.Landing.Z <= 0 ||
                !float.IsFinite(s.Velocity.LengthSquared()) || !float.IsFinite(s.PlatformVelocity.LengthSquared()))
                return f;

            if (!Read(Probe.Face,s,hits,ref f,out var face)) return f;
            f.Reason = Reason.Inconclusive;
            Candidate candidate;
            float overhead = 4;
            if (face.Hit)
            {
                if (Math.Abs(face.Distance-1) > .05f || face.NormalDot < .87f ||
                    !Read(Probe.Top,s,hits,ref f,out var top) || !top.Hit || top.NormalDot < .8f ||
                    !Read(Probe.Back,s,hits,ref f,out var back) || !back.Hit || back.NormalDot < .87f) return f;
                float height = 2.5f-top.Distance, depth = 5-back.Distance;
                f.Height = height;
                f.Thickness = depth;
                if (height < .45f-1e-5f || height > 2.2f) return f;
                if (height > .96f+1e-5f)
                {
                    if (depth < 1) { f.Reason=Reason.Thickness; return f; }
                    f.Shape = Shape.Platform;
                    candidate = Candidate.Climb;
                    if (Math.Abs(s.Landing.Y-height) > .12f || s.Landing.Z < .5f || s.Landing.Z+.5f > depth)
                    { f.Reason=Reason.Support; return f; }
                }
                else
                {
                    if (depth < .1f-1e-5f || depth > .95f+1e-5f) { f.Reason=Reason.Thickness; return f; }
                    if (!Read(Probe.Lintel,s,hits,ref f,out var lintel)) return f;
                    if (lintel.Hit) overhead=1.05f+lintel.Distance;
                    f.Shape = overhead < 3.8f ? Shape.Window : Shape.ThinWall;
                    candidate = f.Shape == Shape.Window ? Candidate.SideJump : Candidate.Vault;
                }
            }
            else
            {
                if (!Read(Probe.Pit,s,hits,ref f,out var pit) || pit.Hit ||
                    !Read(Probe.Far,s,hits,ref f,out var far) || !far.Hit || far.NormalDot < .8f) return f;
                f.Thickness = far.Distance;
                if (far.Distance < .5f || far.Distance > 4) { f.Reason=Reason.Thickness; return f; }
                f.Shape = Shape.Gap;
                candidate = Candidate.Jump;
            }
            if (f.Shape != Shape.Platform && (s.Landing.Z-.5f+1e-5f < f.Thickness ||
                Math.Abs(s.Landing.Y) > .32f)) { f.Reason=Reason.Support; return f; }

            var relative = s.Velocity-s.PlatformVelocity;
            if (!(relative.Z >= 1 && relative.Z <= 10 && Math.Abs(relative.Y) <= 1))
            { f.Reason=Reason.RelativeSpeed; return f; }
            if (Math.Abs(relative.X) > .426f*relative.Z) { f.Reason=Reason.Angle; return f; }
            if (!Read(Probe.Head,s,hits,ref f,out var head) ||
                !Read(Probe.Left,s,hits,ref f,out var left) ||
                !Read(Probe.Right,s,hits,ref f,out var right)) return f;
            f.HeadMargin = Math.Min(overhead,head.Hit ? .05f+head.Distance : 4) - 2.8f;
            f.LeftMargin = (left.Hit ? left.Distance : 2)-.73f;
            f.RightMargin = (right.Hit ? right.Distance : 2)-.73f;
            if (f.HeadMargin < 0) { f.Reason=Reason.Ceiling; return f; }
            if (f.LeftMargin < 0 || f.RightMargin < 0) { f.Reason=Reason.Side; return f; }
            float margin = .12f;
            for (Probe k=Probe.Center; k<Probe.Count; k++)
            {
                if (!Read(k,s,hits,ref f,out var ground)) return f;
                if (!ground.Hit || ground.NormalDot < .8f) { f.Reason=Reason.Support; return f; }
                margin = Math.Min(margin,.12f-Math.Abs(ground.Distance-.5f));
            }
            f.SupportMargin = margin;
            if (margin < 0) { f.Reason=Reason.Support; return f; }
            f.Reason = Reason.Ready;
            f.Action = candidate;
            return f;
        }
    }
}
