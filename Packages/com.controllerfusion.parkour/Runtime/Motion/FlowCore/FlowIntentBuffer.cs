using System;

namespace ControllerFusion.FlowCore
{
    [Flags]
    public enum Intent { None = 0, Jump = 1, WallKick = 2, Traverse = 4, Slide = 8, All = 15 }

    public readonly struct IntentEdge
    {
        public readonly ulong Sequence;
        public readonly double PressedAt, Duration;
        public readonly bool Held;

        internal IntentEdge(ulong sequence, double start, double duration, bool held)
        {
            Sequence = sequence;
            PressedAt = start;
            Duration = duration;
            Held = held;
        }
    }

    // One instance per player. All calls use the same ordered event/simulation clock.
    public sealed class FlowIntentBuffer
    {
        private struct Entry
        {
            public Intent Remaining;
            public ulong Id;
            public double Start, End;
            public bool Held;
            public IntentEdge Sample(double now) => new IntentEdge(Id, Start, (Held ? now : End) - Start, Held);
        }

        private readonly Entry[] entries;
        // Physical state survives expiry, consumption and eviction, never Clear.
        private readonly Entry[] down = new Entry[3];
        private readonly double jump, kick, traverse, slide;
        private Intent enabled = Intent.All;
        private bool paused;
        private double time;
        private ulong sequence;
        private int count;
        public long Evictions { get; private set; }

        public FlowIntentBuffer(int capacity, double jumpWindow, double kickWindow,
            double traverseWindow, double slideWindow)
        {
            if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            entries = new Entry[capacity];
            jump = Window(jumpWindow);
            kick = Window(kickWindow);
            traverse = Window(traverseWindow);
            slide = Window(slideWindow);
        }

        private static double Window(double value) => value >= 0 && !double.IsInfinity(value)
            ? value : throw new ArgumentOutOfRangeException(nameof(value));

        private static int Slot(Intent key) => key switch
        {
            Intent.Jump => 0, Intent.WallKick => 0, Intent.Traverse => 1, Intent.Slide => 2, _ => -1
        };

        public void Clear()
        {
            count = 0;
            Array.Clear(down, 0, down.Length);
            time = double.NegativeInfinity;
        }

        public void Configure(Intent allowed, bool pause)
        {
            enabled = allowed & Intent.All;
            paused = pause;
            if (paused) { Clear(); return; }
            for (int i = 0; i < count; i++) entries[i].Remaining &= enabled;
            for (int i = 0; i < down.Length; i++) down[i].Remaining &= enabled;
        }

        private bool Advance(double now)
        {
            if (paused) return false;
            if (double.IsNaN(now) || double.IsInfinity(now)) { Clear(); return false; }
            if (now < time) Clear();
            time = now;
            int live = 0;
            for (int i = 0; i < count; i++)
            {
                Entry e = entries[i];
                if (now > e.Start + jump) e.Remaining &= ~Intent.Jump;
                if (now > e.Start + kick) e.Remaining &= ~Intent.WallKick;
                if (now > e.Start + slide) e.Remaining &= ~Intent.Slide;
                if (!e.Held && now > e.Start + traverse) e.Remaining &= ~Intent.Traverse;
                if (e.Remaining != 0) entries[live++] = e;
            }
            count = live;
            return true;
        }

        // Jump is Space (both routes). WallKick also permits a dedicated kick-only edge.
        public ulong Press(Intent key, double now)
        {
            int slot = Slot(key);
            if (!Advance(now) || slot < 0 || down[slot].Held || sequence == ulong.MaxValue) return 0;
            Intent routes = enabled & (key == Intent.Jump ? Intent.Jump | Intent.WallKick : key);
            if (routes == 0) return 0;
            if (count == entries.Length)
            {
                Array.Copy(entries, 1, entries, 0, --count);
                Evictions++;
            }
            var edge = new Entry { Id = ++sequence, Start = now, Held = true, Remaining = routes };
            entries[count++] = down[slot] = edge;
            return edge.Id;
        }

        public bool Release(Intent key, double now)
        {
            int slot = Slot(key);
            if (!Advance(now) || slot < 0 || !down[slot].Held) return false;
            ulong id = down[slot].Id;
            down[slot] = default;
            for (int i = 0; i < count; i++)
                if (entries[i].Id == id)
                {
                    entries[i].Held = false;
                    entries[i].End = now;
                    break;
                }
            return true;
        }

        public IntentEdge Held(Intent key, double now)
        {
            int slot = Slot(key);
            return Advance(now) && slot >= 0 && (down[slot].Remaining & key) != 0
                ? down[slot].Sample(now) : default;
        }

        public IntentEdge Peek(Intent key, double now)
        {
            if (Advance(now) && Slot(key) >= 0)
                for (int i = 0; i < count; i++)
                    if ((entries[i].Remaining & key) != 0) return entries[i].Sample(now);
            return default;
        }

        public bool TryConsume(Intent key, ulong id, double now)
        {
            if (Peek(key, now).Sequence != id || id == 0) return false;
            for (int i = 0; i < count; i++)
                if (entries[i].Id == id)
                {
                    entries[i].Remaining = Intent.None;
                    return true;
                }
            return false;
        }
    }
}
