using System;
using System.Numerics;

namespace ControllerFusion.FrameCore
{
    [Flags]
    public enum Valid { Input = 1, Motion = 2, Decision = 4, Presentation = 8, Jump = 16 }
    public enum Support { Unknown, Absent, Present }
    public enum Pose { Other, Falling, Jumping, Rolling, HardLanding, Idle, Running, Sprinting,
        Vault, Dashing, MediumStopping, HardStopping, Walking, Rising, Sliding, LightLanding, LightStopping, Grappling, Count }
    public enum Carry { None, Vault, Roll }

    public readonly struct Controls
    {
        public readonly Vector2 Move;
        public readonly bool Sprint;
        public readonly long JumpId;
        public Controls(Vector2 move, bool sprint, long jumpId = 0) =>
            (Move, Sprint, JumpId) = (move, sprint, jumpId);
    }

    public readonly struct Motion
    {
        public readonly Vector3 Position, Velocity;
        public readonly float Yaw;
        public Motion(Vector3 position, Vector3 velocity, float yaw) =>
            (Position, Velocity, Yaw) = (position, velocity, yaw);
    }

    public readonly struct Decision
    {
        public readonly Pose Pose;
        public readonly long ActionId;
        public Decision(Pose pose, long actionId = 0) => (Pose, ActionId) = (pose, actionId);
    }

    public readonly struct Hint
    {
        public readonly Carry Carry;
        public readonly float EntrySpeed;
        public readonly bool Moving;
        public Hint(Carry carry, float entrySpeed, bool moving) =>
            (Carry, EntrySpeed, Moving) = (carry, entrySpeed, moving);
    }

    public readonly struct Sample
    {
        public readonly long Generation, Frame, Step;
        public readonly double Time;
        public readonly Valid Fields;
        public readonly Controls Input;
        public readonly Support Support;
        public readonly Motion Body;
        public readonly Decision Choice;
        public readonly Hint View;

        public Sample(long generation, long frame, long step, double time, Valid fields,
            Controls input = default, Support support = default, Motion body = default,
            Decision choice = default, Hint view = default)
        {
            Generation = generation;
            Frame = frame;
            Step = step;
            Time = time;
            Fields = fields;
            Input = input;
            Support = support;
            Body = body;
            Choice = choice;
            View = view;
        }

        public bool Has(Valid fields) => (Fields & fields) == fields;
        internal bool Sane => Generation > 0 && Frame >= 0 && Step >= -1 && Time >= 0 &&
            double.IsFinite(Time) && (Fields & ~(Valid.Input | Valid.Motion | Valid.Decision | Valid.Presentation | Valid.Jump)) == 0 &&
            (uint)Support <= (uint)Support.Present &&
            (!Has(Valid.Input) || float.IsFinite(Input.Move.LengthSquared())) &&
            (!Has(Valid.Jump) || Input.JumpId >= 0) &&
            (!Has(Valid.Motion) || (float.IsFinite(Body.Position.LengthSquared()) &&
                float.IsFinite(Body.Velocity.LengthSquared()) && float.IsFinite(Body.Yaw))) &&
            (!Has(Valid.Decision) || ((uint)Choice.Pose < (uint)Pose.Count && Choice.ActionId >= 0)) &&
            (!Has(Valid.Presentation) || ((uint)View.Carry <= (uint)Carry.Roll && float.IsFinite(View.EntrySpeed) && View.EntrySpeed >= 0));
    }
}
