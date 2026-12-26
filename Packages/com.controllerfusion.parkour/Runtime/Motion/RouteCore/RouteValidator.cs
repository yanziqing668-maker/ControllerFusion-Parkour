using System;

namespace ControllerFusion.RouteCore
{
    public enum Motion { Other, Move, Jump, Vault, Roll, Slide, Rise }
    public enum RunPhase { Ready, Running, Failed, Finished }
    public enum Failure
    {
        None, InvalidSample, MissingApproach, Clock, FrameGap, Teleport, Interrupted,
        Bounds, Reverse, WrongAction, BadEntry, MissedAction, NoRecovery, UnsupportedFinish
    }

    public readonly struct RouteFrame
    {
        public readonly double Time, X, Y, Z;
        public readonly Motion Action;
        public readonly bool Supported, Interrupted;

        public RouteFrame(double time, double x, double y, double z, Motion action,
            bool supported, bool interrupted = false)
        {
            Time = time;
            X = x;
            Y = y;
            Z = z;
            Action = action;
            Supported = supported;
            Interrupted = interrupted;
        }

        internal bool Moving => Supported && Action == Motion.Move;
    }

    public readonly struct Link
    {
        public readonly double Entry, Exit, Limit;
        public readonly Motion Required;

        public Link(double entry, double exit, double limit, Motion required)
        {
            Entry = entry;
            Exit = exit;
            Limit = limit;
            Required = required;
        }
    }

    public sealed class Course
    {
        private readonly Link[] links;
        public int Count => links.Length;
        public Link this[int i] => links[i];
        public readonly double Center, HalfWidth, Start, Finish, FloorChange, BeforeFloor, AfterFloor;

        public Course(double center, double halfWidth, double start, double finish,
            double floorChange, double beforeFloor, double afterFloor, params Link[] stages)
        {
            if (stages == null || stages.Length == 0 || !double.IsFinite(center) ||
                !(halfWidth > 0 && double.IsFinite(halfWidth)) || !double.IsFinite(start) ||
                !double.IsFinite(finish) || !double.IsFinite(floorChange) ||
                !double.IsFinite(beforeFloor) || !double.IsFinite(afterFloor))
                throw new ArgumentException("Invalid course");
            double previous = start;
            foreach (var stage in stages)
            {
                if (!(previous <= stage.Entry && stage.Entry < stage.Exit &&
                    stage.Exit < stage.Limit && stage.Limit < finish &&
                    stage.Required >= Motion.Jump && stage.Required <= Motion.Rise))
                    throw new ArgumentException("Invalid link order");
                previous = stage.Limit;
            }
            Center = center;
            HalfWidth = halfWidth;
            Start = start;
            Finish = finish;
            FloorChange = floorChange;
            BeforeFloor = beforeFloor;
            AfterFloor = afterFloor;
            links = (Link[])stages.Clone();
        }

        public static Course M { get; } = new Course(640, 4, 1, 108, 80, 5.5, -.5,
            new Link(14, 21, 31, Motion.Jump), new Link(36, 43, 53, Motion.Jump),
            new Link(56, 65, 72, Motion.Jump), new Link(72, 76, 82, Motion.Vault),
            new Link(84, 94, 107, Motion.Roll));
    }

    public readonly struct Split
    {
        // Relative to interpolated start, except SampleElapsed (relative to sampled start).
        public readonly double Crossing, Elapsed, Segment, SampleElapsed;
        internal Split(double crossing, double elapsed, double previous, double sampled)
        {
            Crossing = crossing;
            Elapsed = elapsed;
            Segment = elapsed - previous;
            SampleElapsed = sampled;
        }
    }

    public sealed class RouteValidator
    {
        private readonly Course course;
        private readonly Split[] splits;
        private RouteFrame last;
        private bool positioned, seen;
        private double furthest, sampledStart, start, crossing;
        private int count;

        public RunPhase Phase { get; private set; }
        public Failure Error { get; private set; }
        public int Completed => Math.Min(course.Count, count);
        public int Retries { get; private set; }
        public double? Best { get; private set; }
        public double Elapsed { get; private set; }
        public double SampleElapsed { get; private set; }
        public ReadOnlySpan<Split> Splits => splits.AsSpan(0, count);

        public RouteValidator(Course course)
        {
            this.course = course ?? throw new ArgumentNullException(nameof(course));
            splits = new Split[course.Count + 1];
        }

        public void Retry()
        {
            if (positioned || Phase != RunPhase.Ready) Retries++;
            Phase = RunPhase.Ready;
            Error = Failure.None;
            count = 0;
            positioned = seen = false;
            Elapsed = SampleElapsed = 0;
            crossing = double.NaN;
        }

        private void Fail(Failure reason)
        {
            Phase = RunPhase.Failed;
            Error = reason;
        }

        private double Cross(in RouteFrame f, double line) =>
            last.Time + (f.Time - last.Time) * ((line - last.Z) / (f.Z - last.Z));

        private void Award(double when)
        {
            double previous = count == 0 ? 0 : splits[count - 1].Elapsed;
            splits[count++] = new Split(crossing - start, when - start, previous, SampleElapsed);
            seen = false;
            crossing = double.NaN;
        }

        public void Sample(in RouteFrame f)
        {
            if (Phase == RunPhase.Failed || Phase == RunPhase.Finished) return;
            if (f.Interrupted) { Fail(Failure.Interrupted); return; }
            if (!double.IsFinite(f.Time) || !double.IsFinite(f.X) || !double.IsFinite(f.Y) ||
                !double.IsFinite(f.Z) || f.Action < Motion.Other || f.Action > Motion.Rise)
            { Fail(Failure.InvalidSample); return; }
            if (!positioned)
            {
                if (f.Z >= course.Start) { Fail(Failure.MissingApproach); return; }
                positioned = true;
                furthest = f.Z;
                last = f;
                return;
            }

            double dt = f.Time - last.Time;
            if (dt <= 0) { Fail(Failure.Clock); return; }
            if (dt > .100001) { Fail(Failure.FrameGap); return; }
            double dx = f.X - last.X, dy = f.Y - last.Y, dz = f.Z - last.Z;
            // Allow a full 20 ms physics step even at 120 Hz.
            double step = Math.Min(1, 25 * Math.Max(.02, dt) + .03);
            if (dx * dx + dy * dy + dz * dz > step * step) { Fail(Failure.Teleport); return; }
            if (Phase == RunPhase.Ready)
            {
                if (f.Z < course.Start) { last = f; return; }
                start = Cross(f, course.Start);
                sampledStart = f.Time;
                furthest = f.Z;
                crossing = double.NaN;
                Phase = RunPhase.Running;
            }
            Elapsed = f.Time - start;
            SampleElapsed = f.Time - sampledStart;
            if (Math.Abs(f.X - course.Center) > course.HalfWidth ||
                f.Y < (f.Z < course.FloorChange ? course.BeforeFloor : course.AfterFloor))
            { Fail(Failure.Bounds); return; }
            double tolerance = seen && f.Action == Motion.Vault ? .30 : .20;
            if (f.Z < furthest - tolerance) { Fail(Failure.Reverse); return; }
            furthest = Math.Max(furthest, f.Z);

            if (count == course.Count)
            {
                if (f.Z >= course.Finish)
                {
                    if (!f.Moving) { Fail(Failure.UnsupportedFinish); return; }
                    crossing = Cross(f, course.Finish);
                    Elapsed = crossing - start;
                    Award(crossing);
                    Phase = RunPhase.Finished;
                    if (!Best.HasValue || Elapsed < Best) Best = Elapsed;
                }
            }
            else
            {
                var link = course[count];
                if (f.Z > link.Limit)
                { Fail(seen ? Failure.NoRecovery : Failure.MissedAction); return; }
                if (f.Action >= Motion.Jump && f.Action != last.Action)
                {
                    if (f.Action != link.Required) { Fail(Failure.WrongAction); return; }
                    if (seen || f.Z < link.Entry || f.Z >= link.Exit)
                    { Fail(Failure.BadEntry); return; }
                    seen = true;
                }
                if (f.Z >= link.Exit)
                {
                    if (!seen) { Fail(Failure.MissedAction); return; }
                    if (double.IsNaN(crossing)) crossing = Cross(f, link.Exit);
                    if (f.Moving) Award(last.Moving && last.Z < link.Exit ? Cross(f, link.Exit) : f.Time);
                }
            }
            last = f;
        }
    }
}
