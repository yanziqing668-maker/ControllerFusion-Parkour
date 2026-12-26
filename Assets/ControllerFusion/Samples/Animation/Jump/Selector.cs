#nullable enable
using System;
using System.Collections.Generic;

namespace ControllerFusion.JumpMatrix
{
    public enum Reason
    {
        Unconfigured, Missing, Duplicate, Plain, NoMatch, Unbound, UnknownDuration,
        ShortWindow, RepeatBlocked, Selected, Cancelled, BarCaught, WallContact, Landed
    }

    public readonly struct Decision
    {
        public readonly Pose Key;
        public readonly Reason Reason;
        public readonly int Rule;
        public readonly bool Manual, Release;
        internal Decision(Reason reason, int rule = 0, Pose key = default, bool manual = false, bool release = false)
            => (Reason, Rule, Key, Manual, Release) = (reason, rule, key, manual, release);
    }

    // Per-player state. Only an accepted action entry can advance the random stream.
    public sealed class Selector
    {
        private readonly Row[] rows;
        private uint random;
        private Pose last;
        private long latest = -1;
        private int activeRule;

        public Selector(Candidate[]? candidates = null, uint seed = 1)
        {
            random = seed;
            rows = new Row[candidates?.Length ?? 0];
            var rules = new HashSet<int>();
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i] = new Row(candidates![i]);
                if (!rules.Add(rows[i].Rule)) throw new ArgumentException("Duplicate rule");
            }
        }

        public Decision Stop(long id, Reason cause)
        {
            if (cause < Reason.Cancelled || cause > Reason.Landed || id < 0)
                return new Decision(Reason.Missing);
            if (id < latest) return new Decision(Reason.Duplicate);
            int release = activeRule;
            activeRule = 0;
            latest = id; // Also consumes a cancellation delivered before entry.
            return new Decision(cause, release, release: release != 0);
        }

        public Decision Enter(long id, in Entry e, int excludedPoses = 0)
        {
            if (id < 0) return new Decision(Reason.Missing);
            if (id <= latest) return new Decision(Reason.Duplicate);
            latest = id;
            activeRule = 0;
            if (rows.Length == 0) return default;
            if (e.Source < Source.Ground || e.Source > Source.Pole ||
                e.Input < Direction.Neutral || e.Input > Direction.Back ||
                !Entry.Known(e.Vx) || !Entry.Known(e.Vz) ||
                !Entry.Known(e.AvailableSeconds) || e.AvailableSeconds < 0)
                return new Decision(Reason.Missing);

            bool acceptsManual = e.Source == Source.Ground || e.Source == Source.Pole;
            if (acceptsManual && (!e.ManualFront.HasValue || !e.ManualSide.HasValue))
                return new Decision(Reason.Missing);
            bool manual = acceptsManual && (e.ManualFront == true || e.ManualSide == true);
            Style style = manual ? (e.ManualFront == true ? Style.Front : Style.Side) : e.Approved;
            if (style == Style.Plain) return new Decision(Reason.Plain);
            if (style < Style.Front || style > Style.Exit) return new Decision(Reason.Missing);
            double x = e.Vx!.Value, z = e.Vz!.Value;
            double speed = Math.Sqrt(x * x + z * z);

            // One bit per eligible key, even if several rules describe the same pose.
            int mask = 0, count = 0;
            Reason why = Reason.NoMatch;
            int rejected = 0;
            foreach (ref readonly Row row in rows.AsSpan())
            {
                if ((excludedPoses & (1 << (int)row.Pose)) != 0) continue;
                if (row.Source != e.Source || row.Input != e.Input || row.Style != style ||
                    speed < row.Min || speed >= row.Max) continue;
                Reason failure = !row.Bound ? Reason.Unbound :
                    !row.Seconds.HasValue ? Reason.UnknownDuration :
                    row.Seconds > e.AvailableSeconds ? Reason.ShortWindow :
                    row.Pose == last ? Reason.RepeatBlocked : Reason.Selected;
                if (failure != Reason.Selected)
                {
                    if (failure > why) { why = failure; rejected = row.Rule; }
                    continue;
                }
                int bit = 1 << (int)row.Pose;
                if ((mask & bit) == 0) count++;
                mask |= bit;
            }
            if (count == 0) return new Decision(why, rejected, manual: manual);
            random = unchecked(random * 1664525u + 1013904223u);
            int pick = (int)(((ulong)random * (uint)count) >> 32);
            foreach (ref readonly Row row in rows.AsSpan())
            {
                int bit = 1 << (int)row.Pose;
                if ((mask & bit) == 0 || row.Source != e.Source || row.Input != e.Input ||
                    speed < row.Min || speed >= row.Max || !row.Bound ||
                    !row.Seconds.HasValue || row.Seconds > e.AvailableSeconds) continue;
                mask &= ~bit;
                if (pick-- != 0) continue;
                last = row.Pose;
                activeRule = row.Rule;
                return new Decision(Reason.Selected, activeRule, last, manual);
            }
            throw new InvalidOperationException();
        }
    }
}
