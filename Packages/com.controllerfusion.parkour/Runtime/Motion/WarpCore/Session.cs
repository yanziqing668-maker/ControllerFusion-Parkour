using System;

namespace ControllerFusion.WarpCore
{
    public enum Result { Proposed, Busy, Invalid, Cancelled, Stale, Accepted, Blocked, Deviated, TooFar }
    public enum Sweep { Rejected, Partial, Full }

    public readonly struct Proposal
    {
        internal readonly Session Owner;
        public readonly long Ticket, Action;
        public readonly float Time;
        public readonly Pose Desired, Delta;
        internal Proposal(Session owner, long ticket, long action, float time, Pose desired, Pose delta)
        {
            Owner = owner;
            Ticket = ticket;
            Action = action;
            Time = time;
            Desired = desired;
            Delta = delta;
        }
    }

    public sealed class Session
    {
        readonly float maxStep, maxTurn, maxTime;
        Plan plan;
        long action, serial;
        float request;
        Proposal pending;
        public float Progress { get; private set; }
        public Pose Actual { get; private set; }

        public Session(float maxStep, float maxTurn, float maxTime)
        {
            if (!(maxStep > 0 && maxTurn > 0 && maxTurn <= 180 && maxTime > 0 && maxTime <= 1) ||
                !float.IsFinite(maxStep)) throw new ArgumentOutOfRangeException();
            (this.maxStep, this.maxTurn, this.maxTime) = (maxStep, maxTurn, maxTime);
        }

        public bool Begin(long instance, Plan next)
        {
            if (next == null || instance <= action || plan != null) return false;
            plan = next;
            action = instance;
            Progress = 0;
            Actual = plan.Raw.Start;
            return true;
        }

        public void Cancel()
        {
            pending = default;
            plan = null;
        }

        bool Live(Target target)
        {
            if (plan != null && plan.Goal.Matches(target)) return true;
            Cancel();
            return false;
        }

        public Result Propose(long instance, float time, Target target, out Proposal proposal)
        {
            proposal = default;
            if (instance != action) return Result.Stale;
            if (!Live(target)) return Result.Cancelled;
            if (!(time > Progress && time <= 1)) return Result.Invalid;
            if (pending.Owner != null)
            {
                if (request != time) return Result.Busy;
                proposal = pending;
                return Result.Proposed;
            }
            float next = MathF.Min(time, MathF.Min(plan.Boundary(Progress), Progress + maxTime));
            Pose desired = plan.Sample(next), delta = desired.From(Actual);
            if (next <= Progress || !delta.Valid || delta.Position.Length() > maxStep || MathF.Abs(delta.Yaw) > maxTurn)
                return Result.TooFar;
            request = time;
            proposal = pending = new Proposal(this, checked(++serial), action, next, desired, delta);
            return Result.Proposed;
        }

        public Result Commit(in Proposal proposal, Target target, Sweep sweep, Pose actual)
        {
            if (proposal.Owner != this || proposal.Ticket != pending.Ticket) return Result.Stale;
            if (!Live(target)) return Result.Cancelled;
            pending = default;
            if (!actual.Valid || (uint)sweep > 2)
            {
                Cancel();
                return Result.Invalid;
            }
            Actual = actual;
            if (sweep != Sweep.Full) return Result.Blocked;
            Pose error = actual.From(proposal.Desired);
            if (error.Position.Length() > .001f || MathF.Abs(error.Yaw) > .01f) return Result.Deviated;
            Progress = proposal.Time;
            if (Progress == 1) Cancel();
            return Result.Accepted;
        }
    }
}
