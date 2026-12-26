using System;

namespace ControllerFusion.ActionCore
{
    public enum Intent { Jump, Dash, Sprint, Grab, Roll }
    public enum Activity { Ground, Slide, WallRun, Landing, Rolling, Sprint, Other }
    public enum Reason
    {
        Ok, Duplicate, Invalid, Stale, Full, Empty, Expired, Locked, Unsupported,
        Clearance, Incompatible, AlreadyActive, Pending, MotorRejected
    }

    public readonly struct Context
    {
        public readonly long Generation, Instance;
        public readonly double Time;
        public readonly Activity Current;
        public readonly bool Interruptible, Supported, Clear;

        public Context(long generation, long instance, double time, Activity current,
            bool interruptible, bool supported, bool clear)
        {
            Generation = generation;
            Instance = instance;
            Time = time;
            Current = current;
            Interruptible = interruptible;
            Supported = supported;
            Clear = clear;
        }
    }

    public readonly struct Proposal
    {
        internal readonly Arbiter Owner;
        public readonly long Ticket, Generation, Instance, Sequence;
        public readonly Intent Kind;
        internal Proposal(Arbiter owner, long ticket, long instance, long sequence, Intent kind)
        {
            Owner = owner;
            Ticket = ticket;
            Generation = owner.Generation;
            Instance = instance;
            Sequence = sequence;
            Kind = kind;
        }
    }

    // One serialized input and simulation stream per actor.
    public sealed class Arbiter
    {
        struct Entry
        {
            public Intent Kind;
            public int Priority;
            public long Sequence;
            public double Until;
        }

        readonly Entry[] queue;
        readonly int[] order = new int[5];
        long serial, ticket, instance, sprinted = -1;
        double clock;
        Proposal pending;
        public long Generation { get; private set; } = 1;

        public Arbiter(int capacity, params Intent[] tieOrder)
        {
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
            queue = new Entry[capacity];
            for (int i=0; i<order.Length; i++) order[i] = i;
            if (tieOrder.Length == 0) return;
            int seen = 0;
            for (int i=0; i<tieOrder.Length; i++)
            {
                int k = (int)tieOrder[i];
                if ((uint)k >= order.Length || (seen & (1<<k)) != 0)
                    throw new ArgumentException(nameof(tieOrder));
                seen |= 1<<k;
                order[k] = i;
            }
            if (seen != 31) throw new ArgumentException(nameof(tieOrder));
        }

        public void Reset()
        {
            Generation = checked(Generation+1);
            Array.Clear(queue,0,queue.Length);
            pending = default;
            serial = instance = 0;
            clock = 0;
            sprinted = -1;
        }

        bool Advance(double now)
        {
            clock = now;
            bool expired = false;
            for (int i=0; i<queue.Length; i++)
            {
                ref Entry e = ref queue[i];
                if (e.Sequence == 0 || e.Until > now) continue;
                if (pending.Sequence == e.Sequence) pending = default;
                if (e.Kind == Intent.Sprint) sprinted = -1;
                e = default;
                expired = true;
            }
            return expired;
        }

        public Reason Submit(long generation, long sequence, double time, Intent kind,
            int priority, double lifetime, bool pressed = true)
        {
            if (generation != Generation) return Reason.Stale;
            if (sequence <= 0 || (uint)kind >= order.Length || !double.IsFinite(time) ||
                time < 0 || !double.IsFinite(time+lifetime) || !(time+lifetime > time) ||
                (!pressed && kind != Intent.Sprint)) return Reason.Invalid;
            if (sequence <= serial) return Reason.Duplicate;
            if (time < clock) return Reason.Stale;
            Advance(time);
            int slot = -1;
            for (int i=0; i<queue.Length; i++)
            {
                ref Entry old = ref queue[i];
                if (old.Sequence == 0) slot = i;
                else if (kind == Intent.Sprint && old.Kind == kind)
                {
                    serial = sequence;
                    if (pressed) old.Until = time+lifetime;
                    else
                    {
                        if (pending.Sequence == old.Sequence) pending = default;
                        old = default;
                        sprinted = -1;
                    }
                    return Reason.Ok;
                }
            }
            if (pressed && slot < 0) return Reason.Full;
            serial = sequence;
            if (pressed) queue[slot] = new Entry { Sequence=sequence, Kind=kind, Priority=priority, Until=time+lifetime };
            return Reason.Ok;
        }

        Reason Gate(Intent kind, in Context c)
        {
            if (!c.Interruptible) return Reason.Locked;
            if (!c.Supported) return Reason.Unsupported;
            if (!c.Clear) return Reason.Clearance;
            if (kind == Intent.Grab) return c.Current == Activity.WallRun ? Reason.Ok : Reason.Incompatible;
            if (kind == Intent.Roll) return c.Current == Activity.Landing ? Reason.Ok : Reason.Incompatible;
            if (kind == Intent.Sprint && (c.Current == Activity.Sprint || sprinted == instance))
                return Reason.AlreadyActive;
            if (c.Current == Activity.Slide) return kind == Intent.Jump ? Reason.Ok : Reason.Incompatible;
            return c.Current == Activity.Ground || c.Current == Activity.Rolling || c.Current == Activity.Sprint
                ? Reason.Ok : Reason.Incompatible;
        }

        bool Better(Entry a, Entry b) => b.Sequence == 0 || a.Priority > b.Priority ||
            (a.Priority == b.Priority && (order[(int)a.Kind] < order[(int)b.Kind] ||
            (a.Kind == b.Kind && a.Sequence < b.Sequence)));

        Reason Observe(in Context c, out bool expired)
        {
            expired = false;
            if (!double.IsFinite(c.Time) || c.Time < 0 || c.Instance < 0 ||
                (uint)c.Current > (uint)Activity.Other) return Reason.Invalid;
            if (c.Generation != Generation || c.Time < clock || c.Instance < instance) return Reason.Stale;
            if (instance != c.Instance) pending = default;
            instance = c.Instance;
            expired = Advance(c.Time);
            return Reason.Ok;
        }

        // Only Ok authorizes dispatch. Pending never issues a second command.
        public Reason Propose(in Context c, out Proposal result)
        {
            result = default;
            Reason state = Observe(c,out bool expired);
            if (state != Reason.Ok) return state;
            if (pending.Ticket != 0) return Reason.Pending;
            Entry winner = default, blocked = default;
            Reason why = expired ? Reason.Expired : Reason.Empty;
            foreach (Entry e in queue)
            {
                if (e.Sequence == 0) continue;
                Reason reason = Gate(e.Kind,c);
                if (reason == Reason.Ok)
                {
                    if (Better(e,winner)) winner = e;
                }
                else if (Better(e,blocked)) { blocked = e; why = reason; }
            }
            if (winner.Sequence == 0) return why;
            result = pending = new Proposal(this,checked(++ticket),instance,winner.Sequence,winner.Kind);
            return Reason.Ok;
        }

        public Reason Complete(in Proposal proposal, in Context live, bool accepted)
        {
            if (proposal.Owner != this || proposal.Ticket != pending.Ticket ||
                proposal.Generation != Generation) return Reason.Stale;
            Reason state = Observe(live,out _);
            if (state != Reason.Ok) return state;
            if (proposal.Instance != live.Instance) return Reason.Stale;
            if (pending.Ticket == 0) return Reason.Expired;
            pending = default;
            if (!accepted) return Reason.MotorRejected;
            state = Gate(proposal.Kind,live);
            if (state != Reason.Ok) return state;
            if (proposal.Kind == Intent.Sprint) sprinted = instance;
            else
                for (int i=0; i<queue.Length; i++)
                    if (queue[i].Sequence == proposal.Sequence) queue[i] = default;
            return Reason.Ok;
        }
    }
}
