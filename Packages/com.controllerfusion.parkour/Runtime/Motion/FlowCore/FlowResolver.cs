using System;

namespace ControllerFusion.FlowCore
{
    public enum FlowPhase { Inactive, Ground, Sprint, Air, Wall, Landing, SlideExit, CarryExit }
    public enum FlowAction
    {
        None, SlideJump, CarryJump, Roll, WallKick, Traverse, Jump, Slide, AutoVault, CatchEdge
    }

    [Flags]
    public enum Ability
    {
        None = 0, Jump = 1, WallKick = 2, Vault = 4, LowClimb = 8, HighClimb = 16,
        Hang = 32, Slide = 64, Roll = 128, All = 255
    }

    public enum Target { Unknown, None, Vault, LowClimb, HighClimb, Ledge }
    public enum Evidence { Unknown, Failed, Verified }
    public enum Rejection
    {
        None, InvalidInput, WrongPhase, NoIntent, Disabled, NoMovement, TooSlow,
        Approach, UnknownGeometry, NoContact, UnsafeLanding, Blocked, WrongTarget
    }

    // Destination is the required landing or swept destination for this probe.
    public readonly struct Probe
    {
        public readonly Evidence Contact, Destination, Headroom;
        public Probe(Evidence contact, Evidence destination, Evidence headroom)
        {
            Contact = contact;
            Destination = destination;
            Headroom = headroom;
        }

        internal Rejection Check()
        {
            if (Contact == Evidence.Failed) return Rejection.NoContact;
            if (Destination == Evidence.Failed) return Rejection.UnsafeLanding;
            if (Headroom == Evidence.Failed) return Rejection.Blocked;
            return Contact == Evidence.Verified && Destination == Evidence.Verified && Headroom == Evidence.Verified
                ? Rejection.None : Rejection.UnknownGeometry;
        }
    }

    public readonly struct FlowSnapshot
    {
        public readonly FlowPhase Phase;
        public readonly Ability Allowed;
        public readonly bool Moving, SprintHeld, RollRequested;
        public readonly float ForwardInput, Speed, ForwardSpeed, VerticalSpeed, ApproachDegrees;
        public readonly Target Obstacle;
        public readonly Probe Support, Wall, Traversal, Slide, Roll;
        public readonly ulong JumpId, KickId, TraverseId, SlideId;

        public FlowSnapshot(FlowPhase phase, Ability allowed, bool moving, float speed,
            float forwardInput, float forwardSpeed, float verticalSpeed, float approachDegrees,
            bool sprintHeld = false, bool rollRequested = false, Target obstacle = Target.Unknown,
            Probe support = default, Probe wall = default, Probe traversal = default,
            Probe slide = default, Probe roll = default, ulong jumpId = 0, ulong kickId = 0,
            ulong traverseId = 0, ulong slideId = 0)
        {
            Phase = phase;
            Allowed = allowed;
            Moving = moving;
            SprintHeld = sprintHeld;
            RollRequested = rollRequested;
            Speed = speed;
            ForwardInput = forwardInput;
            ForwardSpeed = forwardSpeed;
            VerticalSpeed = verticalSpeed;
            ApproachDegrees = approachDegrees;
            Obstacle = obstacle;
            Support = support;
            Wall = wall;
            Traversal = traversal;
            Slide = slide;
            Roll = roll;
            JumpId = jumpId;
            KickId = kickId;
            TraverseId = traverseId;
            SlideId = slideId;
        }
    }

    public readonly struct FlowDecision
    {
        public readonly FlowAction Candidate;
        public readonly Rejection Reason;
        public readonly Intent Consume;
        public readonly ulong Sequence;
        public FlowAction Action => Reason == Rejection.None ? Candidate : FlowAction.None;

        internal FlowDecision(FlowAction candidate, Rejection reason, Intent key = Intent.None, ulong id = 0)
        {
            Candidate = candidate;
            Reason = reason;
            Consume = reason == Rejection.None ? key : Intent.None;
            Sequence = reason == Rejection.None ? id : 0;
        }
    }

    public static class FlowResolver
    {
        // Enum order is priority. Keep the first meaningful failure if nothing succeeds.
        public static FlowDecision Resolve(in FlowSnapshot s)
        {
            var failure = new FlowDecision(FlowAction.None, Rejection.WrongPhase);
            for (FlowAction action = FlowAction.SlideJump; action <= FlowAction.CatchEdge; action++)
            {
                var d = Evaluate(s, action);
                if (d.Reason == Rejection.None) return d;
                if (d.Reason != Rejection.WrongPhase &&
                    (failure.Reason == Rejection.WrongPhase || failure.Reason == Rejection.NoIntent))
                    failure = d;
            }
            return failure;
        }

        public static FlowDecision Evaluate(in FlowSnapshot s, FlowAction action)
        {
            if (!(s.Speed >= 0 && s.Speed <= float.MaxValue && Math.Abs(s.ForwardInput) <= 1 &&
                  Math.Abs(s.VerticalSpeed) <= float.MaxValue && Math.Abs(s.ForwardSpeed) <= float.MaxValue &&
                  s.ApproachDegrees >= 0 && s.ApproachDegrees <= 180))
                return new FlowDecision(action, Rejection.InvalidInput);

            bool ground = s.Phase == FlowPhase.Ground || s.Phase == FlowPhase.Sprint;
            bool air = s.Phase == FlowPhase.Air;
            var wrong = new FlowDecision(action, Rejection.WrongPhase);
            var missing = new FlowDecision(action, Rejection.NoIntent);
            var still = new FlowDecision(action, Rejection.NoMovement);
            switch (action)
            {
                case FlowAction.SlideJump:
                case FlowAction.CarryJump:
                case FlowAction.Jump:
                    if (action == FlowAction.Jump ? !ground :
                        s.Phase != (action == FlowAction.SlideJump ? FlowPhase.SlideExit : FlowPhase.CarryExit))
                        return wrong;
                    if (s.JumpId == 0) return missing;
                    if (!ground && !s.Moving) return still;
                    return Check(action, s.Allowed, Ability.Jump, s.Support, Intent.Jump, s.JumpId);
                case FlowAction.Roll:
                    if (s.Phase != FlowPhase.Landing) return wrong;
                    if (!s.RollRequested) return missing;
                    if (!s.Moving) return still;
                    return Check(action, s.Allowed, Ability.Roll, s.Roll);
                case FlowAction.WallKick:
                    if (!air && s.Phase != FlowPhase.Wall) return wrong;
                    if (s.KickId == 0) return missing;
                    return Check(action, s.Allowed, Ability.WallKick, s.Wall, Intent.WallKick, s.KickId);
                case FlowAction.Traverse:
                    if (!air && !ground) return wrong;
                    if (s.TraverseId == 0) return missing;
                    Ability ability = s.Obstacle switch
                    {
                        Target.Vault => Ability.Vault, Target.LowClimb => Ability.LowClimb,
                        Target.HighClimb => Ability.HighClimb, Target.Ledge when air => Ability.Hang,
                        _ => Ability.None
                    };
                    if (ability == Ability.None) return TargetFailure(action, s.Obstacle);
                    return Check(action, s.Allowed, ability, s.Traversal, Intent.Traverse, s.TraverseId);
                case FlowAction.Slide:
                    if (!ground) return wrong;
                    if (s.SlideId == 0) return missing;
                    if (!s.Moving) return still;
                    if (s.Speed < 4) return new FlowDecision(action, Rejection.TooSlow);
                    return Check(action, s.Allowed, Ability.Slide, s.Slide, Intent.Slide, s.SlideId);
                case FlowAction.AutoVault:
                case FlowAction.CatchEdge:
                    bool vault = action == FlowAction.AutoVault;
                    if (vault ? s.Phase != FlowPhase.Sprint : !air) return wrong;
                    if (!s.SprintHeld || !s.Moving || s.ForwardInput < .6f) return missing;
                    if (s.Speed < 5 || s.ForwardSpeed < 5) return new FlowDecision(action, Rejection.TooSlow);
                    // acos(.92) in degrees, matching TryFlowObstacle.
                    if (s.VerticalSpeed < -5 || s.ApproachDegrees > 23.073918f)
                        return new FlowDecision(action, Rejection.Approach);
                    if (s.Obstacle != (vault ? Target.Vault : Target.Ledge)) return TargetFailure(action, s.Obstacle);
                    return Check(action, s.Allowed, vault ? Ability.Vault : Ability.Hang, s.Traversal);
                default:
                    return wrong;
            }
        }

        private static FlowDecision TargetFailure(FlowAction action, Target target) =>
            new FlowDecision(action, target == Target.Unknown ? Rejection.UnknownGeometry : Rejection.WrongTarget);

        private static FlowDecision Check(FlowAction action, Ability allowed, Ability required, Probe probe,
            Intent key = Intent.None, ulong id = 0) =>
            new FlowDecision(action, (allowed & required) == 0 ? Rejection.Disabled : probe.Check(), key, id);
    }
}
