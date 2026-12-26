using System;

namespace ControllerFusion.ClipCore
{
    public enum Semantic { None, FrontJump, SideJump, Vault, Roll, Slide, Rise, Land }
    public enum Support { Any, Left, Right }

    [Flags]
    public enum Rejection
    {
        None=0, Invalid=1, Interrupted=2, NoRows=4, Speed=8, Direction=16,
        Duration=32, Foot=64, Clearance=128, MissingContact=256
    }

    // Offline authoring row. Times in seconds, direction in degrees.
    public struct Clip
    {
        public int Id;
        public Semantic Action;
        public Support Foot;
        public float Minimum, Nominal, Maximum, Heading, Tolerance, Seconds, Clearance;
        public float? ContactStart, ContactEnd;
    }

    public struct Query
    {
        public Semantic Action;
        public Support Foot;
        public float Speed, Heading, Available, Clearance;
        public int PreferredId, CurrentId, LastId, PreviousId;
        public bool Interrupted;
        public float? ContactAt;
    }

    public readonly struct Score
    {
        public readonly int Id;
        public readonly double Speed, Direction, Duration, Foot, Clearance, Contact, Repeat, Switch, Preference;
        public double Cost => Speed+Direction+Duration+Foot+Clearance+Contact+Repeat+Switch+Preference;

        internal Score(in Clip clip, in Query q, double angle)
        {
            Id = clip.Id;
            Speed = Math.Abs((double)q.Speed-clip.Nominal)/Math.Max(.1,clip.Maximum-clip.Minimum);
            Direction = angle/180;
            Duration = (q.Available-clip.Seconds)/q.Available;
            Foot = clip.Foot == Support.Any && q.Foot != Support.Any ? .06 : 0;
            Clearance = .05/(1+((double)q.Clearance-clip.Clearance));
            Contact = 0;
            if (q.ContactAt.HasValue)
            {
                double t = q.ContactAt.Value;
                Contact = Math.Max(0,Math.Max(clip.ContactStart.Value-t,t-clip.ContactEnd.Value))/q.Available;
            }
            Repeat = Id == q.LastId ? .25 : Id == q.PreviousId ? .1 : 0;
            Switch = q.CurrentId != 0 && Id != q.CurrentId ? .12 : 0;
            Preference = Id == q.PreferredId ? -1 : 0;
        }

        internal bool Before(in Score other) => other.Id == 0 || Cost < other.Cost ||
            (Cost == other.Cost && Id < other.Id);
    }

    public readonly struct Selection
    {
        public readonly Score First, Alternate;
        public readonly Rejection Rejected;
        public bool Fallback => First.Id == 0;
        internal Selection(Rejection rejected, Score first=default, Score alternate=default)
        {
            Rejected = rejected;
            First = first;
            Alternate = alternate;
        }
    }

    public sealed class ClipIndex
    {
        readonly Clip[] rows;
        readonly int[] offsets = new int[(int)Semantic.Land+2];

        static bool ActionValid(Semantic action) => action > Semantic.None && action <= Semantic.Land;
        static bool Nonnegative(float x) => x >= 0 && float.IsFinite(x);

        public ClipIndex(ReadOnlySpan<Clip> table)
        {
            rows = table.ToArray();
            var ids = new System.Collections.Generic.HashSet<int>();
            foreach (Clip c in rows)
            {
                if (c.Id <= 0 || !ids.Add(c.Id) || !ActionValid(c.Action) || (uint)c.Foot > 2 ||
                    !(0 <= c.Minimum && c.Minimum <= c.Nominal && c.Nominal <= c.Maximum && float.IsFinite(c.Maximum)) ||
                    !(Math.Abs(c.Heading) <= 180 && c.Tolerance >= 0 && c.Tolerance <= 180) ||
                    !(c.Seconds > 0 && float.IsFinite(c.Seconds)) || !Nonnegative(c.Clearance) ||
                    c.ContactStart.HasValue != c.ContactEnd.HasValue ||
                    (c.ContactStart.HasValue && !(0 <= c.ContactStart && c.ContactStart <= c.ContactEnd &&
                        c.ContactEnd <= c.Seconds)))
                    throw new ArgumentException("Invalid clip or duplicate ID: "+c.Id,nameof(table));
                offsets[(int)c.Action+1]++;
            }
            Array.Sort(rows,(a,b)=>a.Action==b.Action ? a.Id.CompareTo(b.Id) :
                ((int)a.Action).CompareTo((int)b.Action));
            for (int i=1; i<offsets.Length; i++) offsets[i] += offsets[i-1];
        }

        public ReadOnlySpan<Clip> Entries(Semantic action) => ActionValid(action)
            ? rows.AsSpan(offsets[(int)action], offsets[(int)action+1]-offsets[(int)action]) : default;

        public Selection Choose(in Query q)
        {
            if (q.Interrupted) return new Selection(Rejection.Interrupted);
            if (!ActionValid(q.Action) || (uint)q.Foot > 2 || !Nonnegative(q.Speed) ||
                !(Math.Abs(q.Heading) <= 180 && q.Available > 0 && float.IsFinite(q.Available)) ||
                !Nonnegative(q.Clearance) || q.PreferredId < 0 || q.CurrentId < 0 ||
                q.LastId < 0 || q.PreviousId < 0 ||
                (q.ContactAt.HasValue && !(q.ContactAt >= 0 && q.ContactAt <= q.Available)))
                return new Selection(Rejection.Invalid);

            var options = Entries(q.Action);
            if (options.IsEmpty) return new Selection(Rejection.NoRows);
            Score first = default, alternate = default;
            var rejected = Rejection.None;
            foreach (ref readonly Clip c in options)
            {
                double angle = Math.Abs((double)c.Heading-q.Heading);
                angle = Math.Min(angle,360-angle);
                var why = Rejection.None;
                if (q.Speed < c.Minimum || q.Speed > c.Maximum) why |= Rejection.Speed;
                if (angle > c.Tolerance) why |= Rejection.Direction;
                if (c.Seconds > q.Available) why |= Rejection.Duration;
                if (c.Foot != Support.Any && c.Foot != q.Foot) why |= Rejection.Foot;
                if (c.Clearance > q.Clearance) why |= Rejection.Clearance;
                if (q.ContactAt.HasValue && !c.ContactStart.HasValue) why |= Rejection.MissingContact;
                if (why != Rejection.None) { rejected |= why; continue; }

                var score = new Score(c,q,angle);
                if (score.Before(first)) { alternate = first; first = score; }
                else if (score.Before(alternate)) alternate = score;
            }
            return new Selection(rejected,first,alternate);
        }
    }
}
