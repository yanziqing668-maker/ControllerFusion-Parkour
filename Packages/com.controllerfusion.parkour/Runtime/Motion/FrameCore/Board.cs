using System;
using System.Numerics;

namespace ControllerFusion.FrameCore
{
    [Flags]
    public enum Change { Jump = 1, Land = 2, Leave = 4, Pose = 8, Action = 16, Validity = 32, Support = 64 }
    public enum Read { Empty, Event, Overflow, Reset, WrongOwner }
    public enum Publish { Accepted, Invalid, Stale, Duplicate }

    public readonly struct Edge
    {
        public readonly Sample Before, After;
        public readonly Change Changes;
        internal Edge(Sample before, Sample after, Change changes) =>
            (Before, After, Changes) = (before, after, changes);
    }

    public struct Cursor
    {
        internal Board Owner;
        internal long Generation, Next;
    }

    public readonly struct Pair
    {
        public readonly Sample Previous, Current;
        readonly bool broken;
        internal Pair(Sample previous, Sample current, bool broken) =>
            (Previous, Current, this.broken) = (previous, current, broken);

        public bool TryDisplay(float fraction, out Motion motion)
        {
            motion = default;
            if (broken || !(fraction >= 0 && fraction <= 1) || Previous.Generation != Current.Generation ||
                !Previous.Has(Valid.Motion) || !Current.Has(Valid.Motion) || Current.Time <= Previous.Time)
                return false;
            Motion a = Previous.Body, b = Current.Body;
            float yaw = a.Yaw % 360;
            float delta = ((b.Yaw % 360 - yaw) % 360 + 540) % 360 - 180;
            motion = new Motion(Vector3.Lerp(a.Position, b.Position, fraction),
                Vector3.Lerp(a.Velocity, b.Velocity, fraction), (yaw + delta * fraction + 720) % 360);
            return true;
        }
    }

    public sealed class Board
    {
        readonly Edge[] ring;
        long generation = 1, count, jump;
        Sample previous, current;
        bool broken;

        public Board(int capacity)
        {
            if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            ring = new Edge[capacity];
        }

        public long Generation { get { lock (ring) return generation; } }
        public Pair Snapshot() { lock (ring) return new Pair(previous, current, broken); }

        public long Reset()
        {
            lock (ring)
            {
                generation = checked(generation + 1);
                previous = current = default;
                count = jump = 0;
                broken = false;
                return generation;
            }
        }

        public Publish Write(in Sample next)
        {
            lock (ring)
            {
                if (!next.Sane) return Publish.Invalid;
                if (next.Generation != generation) return Publish.Stale;
                bool first = current.Generation == 0;
                if (!first)
                {
                    if (next.Frame < current.Frame || next.Step < current.Step || next.Time < current.Time)
                        return Publish.Stale;
                    if (next.Frame == current.Frame && next.Step == current.Step) return Publish.Duplicate;
                }

                Change flags = 0;
                if (next.Has(Valid.Jump) && next.Input.JumpId > jump)
                {
                    jump = next.Input.JumpId;
                    flags |= Change.Jump;
                }
                if (!first)
                {
                    if (next.Fields != current.Fields) flags |= Change.Validity;
                    if (next.Support != current.Support) flags |= Change.Support;
                    if (current.Support == Support.Absent && next.Support == Support.Present) flags |= Change.Land;
                    if (current.Support == Support.Present && next.Support == Support.Absent) flags |= Change.Leave;
                    if (current.Has(Valid.Decision) && next.Has(Valid.Decision))
                    {
                        if (current.Choice.Pose != next.Choice.Pose) flags |= Change.Pose;
                        if (current.Choice.ActionId != next.Choice.ActionId) flags |= Change.Action;
                    }
                    if (next.Frame != current.Frame)
                    {
                        previous = current;
                        broken = false;
                    }
                }
                broken |= !next.Has(Valid.Motion);
                if (flags != 0) ring[count++ % ring.Length] = new Edge(current, next, flags);
                current = next;
                return Publish.Accepted;
            }
        }

        public Read Next(ref Cursor cursor, out Edge edge)
        {
            lock (ring)
            {
                edge = default;
                if (cursor.Owner != null && cursor.Owner != this) return Read.WrongOwner;
                if (cursor.Generation != generation)
                {
                    bool reset = cursor.Owner != null;
                    cursor = new Cursor { Owner = this, Generation = generation };
                    if (reset) return Read.Reset;
                }
                if (cursor.Next < count - ring.Length)
                {
                    cursor.Next = count - ring.Length;
                    return Read.Overflow;
                }
                if (cursor.Next == count) return Read.Empty;
                edge = ring[cursor.Next++ % ring.Length];
                return Read.Event;
            }
        }
    }
}
