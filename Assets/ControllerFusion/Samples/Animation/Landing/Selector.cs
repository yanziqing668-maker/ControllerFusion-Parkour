#nullable enable
using System;
using System.Collections.Generic;

namespace ControllerFusion.LandingMatrix
{
    public enum Pose { KeepExisting, Land, SprintLand, LandingIdle, Brace }
    public enum StateRequest { KeepExisting }
    public enum Reason { Unconfigured, Missing, Duplicate, ProtectedState, Unbound, Selected }
    public static class Keys
    {
        public const string Land = "Land", Sprint = "SprintLand", Idle = "LandingIdle";
        public const string Brace = "Brace"; // Pending local binding
        internal static Pose Parse(string key) => key switch
        {
            Land => Pose.Land, Sprint => Pose.SprintLand, Idle => Pose.LandingIdle,
            Brace => Pose.Brace, _ => throw new ArgumentException("Unknown landing key: " + key)
        };
    }

    public readonly struct Band
    {
        public readonly float Min;
        public readonly string Still, Moving;
        public Band(float min, string still, string moving) => (Min, Still, Moving) = (min, still, moving);
    }

    public readonly struct Decision
    {
        public StateRequest Request => StateRequest.KeepExisting;
        public readonly Pose Key;
        public readonly Reason Reason;
        public readonly int Rule;
        public readonly bool FloorRaised, Fast;
        internal Decision(Reason reason, Pose key = default, int rule = 0, bool floor = false, bool fast = false)
            => (Reason, Key, Rule, FloorRaised, Fast) = (reason, key, rule, floor, fast);
    }

    public sealed class Table
    {
        private readonly (float Min, Pose Still, Pose Move)[] rows;
        private readonly HashSet<Pose> bindings = new HashSet<Pose>();
        private readonly float? fastAt, floorAt;
        private readonly Pose fastKey;
        private readonly int floorIndex;

        public Table(Band[] bands, string[] boundKeys, float? fastAt = null, string? fastPose = null,
            float? floorAt = null, int floorIndex = 0)
        {
            if (bands == null || bands.Length == 0 || bands[0].Min != 0 || boundKeys == null ||
                (fastAt.HasValue != (fastPose != null)) ||
                (fastAt.HasValue && (!Authority.Known(fastAt) || fastAt <= 0)) ||
                (floorAt.HasValue ? !Authority.Known(floorAt) || floorAt < 0 ||
                 floorIndex <= 0 || floorIndex >= bands.Length : floorIndex != 0))
                throw new ArgumentException("Invalid thresholds, bindings or overrides");
            this.fastAt = fastAt;
            this.floorAt = floorAt;
            this.floorIndex = floorIndex;
            if (fastPose != null) fastKey = Keys.Parse(fastPose);
            foreach (var key in boundKeys) bindings.Add(Keys.Parse(key));
            rows = new (float, Pose, Pose)[bands.Length];
            for (int i = 0; i < rows.Length; i++)
            {
                var b = bands[i];
                if (!float.IsFinite(b.Min) || i > 0 && b.Min <= rows[i - 1].Min)
                    throw new ArgumentException("Bands must increase from zero");
                rows[i] = (b.Min, Keys.Parse(b.Still), Keys.Parse(b.Moving));
            }
        }

        // Conditional on a vertical cap, before authority and binding checks.
        public IEnumerable<string> Audit(float cap)
        {
            if (!float.IsFinite(cap) || cap < 0) throw new ArgumentOutOfRangeException(nameof(cap));
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                yield return $"band {i} min={row.Min} cap={cap} " +
                    (row.Min <= cap ? "reachable" : i == floorIndex ? "floor-only" : "unreachable");
                if (!bindings.Contains(row.Still)) yield return $"missing {i} still {row.Still}";
                if (!bindings.Contains(row.Move)) yield return $"missing {i} moving {row.Move}";
            }
            if (fastAt.HasValue && !bindings.Contains(fastKey)) yield return $"missing fast {fastKey}";
        }

        internal Decision Resolve(float x, float y, float z, bool moving, float? drop)
        {
            if (floorAt.HasValue && !Authority.Known(drop)) return new Decision(Reason.Missing);
            float down = Math.Max(0, -y);
            int i = 0;
            while (i + 1 < rows.Length && down >= rows[i + 1].Min) i++;
            bool floor = drop >= floorAt && i < floorIndex;
            if (floor) i = floorIndex;
            bool fast = moving && Math.Sqrt((double)x * x + (double)z * z) >= fastAt;
            Pose key = fast ? fastKey : moving ? rows[i].Move : rows[i].Still;
            int rule = 1 + 3 * i + (fast ? 2 : moving ? 1 : 0);
            return bindings.Contains(key) ? new Decision(Reason.Selected, key, rule, floor, fast)
                : new Decision(Reason.Unbound, Pose.KeepExisting, rule, floor, fast);
        }
    }

    // One instance per player. Use the same increasing flight id for all contact callbacks.
    public sealed class Selector
    {
        private long last = -1;
        private readonly Table? table;
        public Selector(Table? table = null) => this.table = table;

        public Decision Land(long flight, Landing actual, float? vx, float? vy, float? vz, bool? moving, float? drop)
        {
            if (flight < 0) return new Decision(Reason.Missing);
            if (flight <= last) return new Decision(Reason.Duplicate);
            last = flight;
            if (table == null) return default;
            if (actual == Landing.Roll || actual == Landing.Hard) return new Decision(Reason.ProtectedState);
            if (actual != Landing.Light || !moving.HasValue ||
                !Authority.Known(vx) || !Authority.Known(vy) || !Authority.Known(vz))
                return new Decision(Reason.Missing);
            return table.Resolve(vx!.Value, vy!.Value, vz!.Value, moving.Value, drop);
        }
    }
}

