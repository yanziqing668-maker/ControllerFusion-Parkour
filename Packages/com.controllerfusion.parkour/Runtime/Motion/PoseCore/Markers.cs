using System;

namespace ControllerFusion.PoseCore
{
    public enum Policy { Live, Replay, Both }
    public enum Move { Advance, Pause, Seek, Replay }
    public enum Delivery { Ok, Invalid, Stale, BufferFull, Split }

    public readonly struct Marker
    {
        public readonly int Id;
        public readonly double Phase;
        public readonly Policy Policy;
        public Marker(int id, double phase, Policy policy) => (Id, Phase, Policy) = (id, phase, policy);
    }

    public readonly struct Cue
    {
        internal readonly Markers Owner;
        internal readonly long Epoch;
        public readonly long Life;
        public readonly int Id, Cycle;
        public readonly bool Replay;

        internal Cue(Markers owner, long epoch, long life, int id, int cycle, bool replay)
        {
            Owner = owner;
            Epoch = epoch;
            Life = life;
            Id = id;
            Cycle = cycle;
            Replay = replay;
        }
    }

    public sealed class Markers
    {
        readonly Marker[] markers;
        long latest, epoch;
        double position, high;
        bool active, loop, includeStart;

        public Markers(ReadOnlySpan<Marker> source)
        {
            for (int i = 0; i < source.Length; i++)
            {
                Marker m = source[i];
                if (m.Id <= 0 || !(m.Phase >= 0 && m.Phase <= 1) || (uint)m.Policy > 2 ||
                    (i > 0 && m.Phase < source[i - 1].Phase)) throw new ArgumentException(nameof(source));
                for (int j = 0; j < i; j++)
                    if (source[j].Id == m.Id) throw new ArgumentException(nameof(source));
            }
            markers = source.ToArray();
        }

        public bool Begin(long life, bool looping, double start = 0)
        {
            if (life <= latest || !(start >= 0 && start <= 1)) return false;
            latest = life;
            position = start;
            high = -1;
            includeStart = active = true;
            loop = looping;
            epoch++;
            return true;
        }

        public void Cancel() => active = false;
        public bool Current(in Cue cue) => active && cue.Owner == this && cue.Life == latest && cue.Epoch == epoch;

        // Unwrapped time. Count first so a short destination never partially consumes an interval.
        public Delivery Step(long life, double to, Move mode, Span<Cue> output, out int count)
        {
            count = 0;
            if (!active || life != latest) return Delivery.Stale;
            if (!(to >= 0 && to <= (loop ? 100000000 : 1)) || (uint)mode > 3) return Delivery.Invalid;
            if (mode == Move.Pause) return Delivery.Ok;
            if (mode == Move.Seek)
            {
                position = to;
                high = Math.Max(high, to);
                epoch++;
                includeStart = false;
                return Delivery.Ok;
            }
            if (to < position) return Delivery.Invalid;
            if (to - position > 256) return Delivery.Split;
            bool replay = mode == Move.Replay;
            int last = loop ? (int)to : 0;
            for (int pass = 0; pass < 2; pass++)
            {
                count = 0;
                for (int cycle = loop ? (int)position : 0; cycle <= last; cycle++)
                {
                    foreach (Marker marker in markers)
                    {
                        double at = cycle + marker.Phase;
                        if (at > to || at < position || (at == position && !includeStart)) continue;
                        if (replay ? marker.Policy == Policy.Live : marker.Policy == Policy.Replay || at <= high) continue;
                        if (pass == 1) output[count] = new Cue(this, epoch, latest, marker.Id, cycle, replay);
                        count++;
                    }
                }
                if (count > output.Length) return Delivery.BufferFull;
            }
            includeStart = false;
            position = to;
            high = Math.Max(high, to);
            return Delivery.Ok;
        }
    }
}
