using System;
using System.Numerics;

namespace ControllerFusion.FootCore
{
    public enum Side { None, Left, Right }
    public enum Command { Free, Lock, Hold, Release }

    public struct Foot
    {
        public Vector3 LocalAnkle, LocalToe, Ankle, Toe;
        public bool Grounded;
        public Vector3 GroundPoint, Normal, PlatformVelocity;
        public long Platform;
    }

    public struct Frame
    {
        public Foot Left, Right;
        public float Delta, Phase;
        public bool Interrupted, Disabled, Flip, Teleported;
    }

    public readonly struct Contact
    {
        public readonly Command Intent;
        public readonly float Confidence;
        public readonly Vector3 Drift;
        public bool Locked => Intent == Command.Lock || Intent == Command.Hold;

        internal Contact(Command intent, float confidence, Vector3 drift)
        {
            Intent = intent;
            Confidence = confidence;
            Drift = drift;
        }
    }

    public readonly struct Estimate
    {
        public readonly Contact Left, Right;
        public readonly Side Support;
        internal Estimate(Contact left, Contact right, Side support)
        {
            Left = left;
            Right = right;
            Support = support;
        }
    }

    public sealed class ContactEstimator
    {
        struct Track
        {
            public Foot Prior;
            public bool Sampled, Locked;
            public Vector3 Anchor;
            public float Enter, Exit;

            public Contact Revoke()
            {
                var command = Locked ? Command.Release : Command.Free;
                this = default;
                return new Contact(command,0,default);
            }

            public bool Jumped(in Foot f, float dt)
            {
                float limit = .45f + 14*dt;
                return Sampled && (Vector3.Distance(f.Ankle,Prior.Ankle)>limit ||
                    Vector3.Distance(f.Toe,Prior.Toe)>limit);
            }

            public Contact Update(in Foot f, float dt, float prior)
            {
                if (!f.Grounded || (Sampled && Prior.Platform != f.Platform)) return Revoke();
                var normal = Vector3.Normalize(f.Normal);
                if (normal.Y < .7f) return Revoke();
                if (!Sampled)
                {
                    Prior = f;
                    Sampled = true;
                    return default;
                }

                float ankle = Math.Abs(Vector3.Dot(f.Ankle-f.GroundPoint,normal)-.09f);
                float toe = Math.Abs(Vector3.Dot(f.Toe-f.GroundPoint,normal)-.025f);
                float height = Math.Max(ankle,toe);
                float relative = Math.Max(((f.Ankle-Prior.Ankle)/dt-f.PlatformVelocity).Length(),
                    ((f.Toe-Prior.Toe)/dt-f.PlatformVelocity).Length());
                float local = Math.Max(Vector3.Distance(f.LocalAnkle,Prior.LocalAnkle),
                    Vector3.Distance(f.LocalToe,Prior.LocalToe))/dt;
                Prior = f;
                float confidence = Clamp(1-height/.12f)*Clamp(1-relative/1.8f)*
                    (.8f+.2f*prior)*Clamp(1-Math.Max(0,local-10)/6);
                Vector3 center = (f.Ankle+f.Toe)*.5f;
                if (!Locked)
                {
                    Enter = confidence >= .72f ? Enter+dt : 0;
                    if (Enter+1e-6f < .05f) return new Contact(Command.Free,confidence,default);
                    Locked = true;
                    Anchor = center;
                    return new Contact(Command.Lock,confidence,default);
                }

                Anchor += f.PlatformVelocity*dt;
                Vector3 drift = center-Anchor;
                Exit = confidence <= .38f ? Exit+dt : 0;
                if (Exit+1e-6f >= .04f || drift.Length() > .18f)
                {
                    Locked = false;
                    Enter = Exit = 0;
                    return new Contact(Command.Release,confidence,drift);
                }
                return new Contact(Command.Hold,confidence,drift);
            }
        }

        Track left, right;
        Side support;
        float switchTime;

        public Estimate Reset()
        {
            support = Side.None;
            switchTime = 0;
            return new Estimate(left.Revoke(),right.Revoke(),support);
        }

        public Estimate Update(in Frame frame)
        {
            float dt = frame.Delta;
            if (!(dt >= .0001f && dt <= .1f && frame.Phase >= 0 && frame.Phase <= 1) ||
                frame.Disabled || frame.Interrupted || frame.Flip || frame.Teleported ||
                !Valid(frame.Left) || !Valid(frame.Right) ||
                left.Jumped(frame.Left,dt) || right.Jumped(frame.Right,dt)) return Reset();

            float phase = Math.Abs(frame.Phase-.5f)*2;
            Contact l = left.Update(frame.Left,dt,phase);
            Contact r = right.Update(frame.Right,dt,1-phase);
            if (!l.Locked || !r.Locked)
            {
                support = l.Locked ? Side.Left : r.Locked ? Side.Right : Side.None;
                switchTime = 0;
            }
            else
            {
                float diff = l.Confidence-r.Confidence;
                if (support == Side.None) support = diff >= 0 ? Side.Left : Side.Right;
                bool otherWins = support == Side.Left ? diff < -.08f : diff > .08f;
                switchTime = otherWins ? switchTime+dt : 0;
                if (switchTime+1e-6f >= .06f)
                {
                    support = support == Side.Left ? Side.Right : Side.Left;
                    switchTime = 0;
                }
            }
            return new Estimate(l,r,support);
        }

        static bool Bounded(Vector3 v) => v.LengthSquared() <= 1e12f;
        static bool Valid(in Foot f) => Bounded(f.Ankle) && Bounded(f.Toe) &&
            Bounded(f.LocalAnkle) && Bounded(f.LocalToe) && (!f.Grounded ||
            (Bounded(f.GroundPoint) && Bounded(f.Normal) && f.Normal.LengthSquared() > 1e-8f &&
             f.PlatformVelocity.LengthSquared() <= 10000));
        static float Clamp(float value) => Math.Clamp(value,0,1);
    }
}
