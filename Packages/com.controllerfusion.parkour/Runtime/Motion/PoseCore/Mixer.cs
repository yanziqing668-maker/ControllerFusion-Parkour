using System;

namespace ControllerFusion.PoseCore
{
    public interface IClockView
    {
        long Life { get; }
        float Attack { get; }
        float Release { get; }
        float Phase { get; }
        bool Finished { get; }
    }

    public interface IPhaseMap
    {
        bool TryMap(int source, int target, float phase, out float start);
    }

    public readonly struct Play
    {
        public readonly int Clip;
        public readonly long Action, Life;
        public readonly float Weight, Phase, IK;
        public readonly bool StateEnded;

        internal Play(int clip, long action, long life, float weight, float phase, float peak, bool ended)
        {
            Clip = clip;
            Action = action;
            Life = life;
            Weight = weight;
            Phase = phase;
            IK = peak > 0 ? Math.Min(1, weight / peak) : 0;
            StateEnded = ended;
        }
    }

    public sealed class Mixer
    {
        struct Slot
        {
            public int Clip;
            public long Action, Life;
            public float Origin, Weight, Peak, Phase, Start;
            public bool Ended;
        }

        readonly Slot[] slots;
        long latest;
        float attack, release;
        public int Count { get; private set; }

        public Mixer(int capacity)
        {
            if (capacity < 2) throw new ArgumentOutOfRangeException(nameof(capacity));
            slots = new Slot[capacity];
        }

        static bool Unit(float x) => x >= 0 && x <= 1;

        public bool Reset(int baseClip, long life, float phase = 0)
        {
            if (life <= latest || baseClip <= 0 || !Unit(phase)) return false;
            slots[0] = new Slot { Clip = baseClip, Life = life, Phase = phase, Weight = 1 };
            Count = 1;
            latest = life;
            return true;
        }

        public Play this[int index]
        {
            get
            {
                if ((uint)index >= Count) throw new ArgumentOutOfRangeException(nameof(index));
                ref Slot s = ref slots[index];
                return new Play(s.Clip, s.Action, s.Life, s.Weight, s.Phase, s.Peak, s.Ended);
            }
        }

        public bool Begin(long action, long life, int clip, float peak, IPhaseMap map = null)
        {
            if (Count == 0 || clip <= 0 || life <= latest || action <= 0 || !Unit(peak) || peak == 0)
                return false;
            int visible = 0, source = 0;
            for (int i = 0; i < Count; i++)
            {
                if (slots[i].Weight > slots[source].Weight) source = i;
                if (i == 0 || slots[i].Weight > 0) visible++;
            }
            if (visible == slots.Length) return false;
            float start = 0;
            if (map != null && (!map.TryMap(slots[source].Clip, clip, slots[source].Phase, out start) ||
                !Unit(start))) return false;
            Compact();
            for (int i = 0; i < Count; i++) slots[i].Origin = slots[i].Weight;
            slots[Count++] = new Slot { Action = action, Life = life, Clip = clip, Peak = peak,
                Start = start, Phase = start };
            latest = life;
            attack = release = 0;
            return true;
        }

        void Compact()
        {
            int n = 1;
            for (int i = 1; i < Count; i++)
                if (slots[i].Weight > 0) slots[n++] = slots[i];
            Count = n;
        }

        public bool EndState(long action)
        {
            if (action <= 0) return false;
            bool found = false;
            for (int i = 1; i < Count; i++)
                if (slots[i].Action == action) found = slots[i].Ended = true;
            return found;
        }

        // Host-owned phases for the base and fading voices.
        public bool SetPhase(long life, float phase)
        {
            if (!Unit(phase)) return false;
            for (int i = 0; i < Count; i++)
                if (slots[i].Life == life && (i == 0 || i < Count - 1))
                {
                    slots[i].Phase = phase;
                    return true;
                }
            return false;
        }

        public bool Apply(IClockView clock)
        {
            if (Count < 2 || clock == null || clock.Life != latest) return false;
            float a = clock.Attack, r = clock.Release, phase = clock.Phase;
            if (!Unit(a) || !Unit(r) || !Unit(phase) || a < attack || r < release ||
                (release > 0 && a != attack) || (clock.Finished && r != 1)) return false;
            attack = a;
            release = r;
            ref Slot top = ref slots[Count - 1];
            top.Phase = top.Start + phase;
            if (top.Phase > 1) top.Phase -= 1;
            top.Weight = top.Peak * a * (1 - r);
            float rest = 1 - top.Weight;
            for (int i = 1; i < Count - 1; i++)
            {
                slots[i].Weight = slots[i].Origin * (1 - a) * (1 - r);
                rest -= slots[i].Weight;
            }
            slots[0].Weight = Math.Max(0, rest);
            if (r == 1) Count = 1;
            else if (a == 1) Compact();
            return true;
        }
    }
}
