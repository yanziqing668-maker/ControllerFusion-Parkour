using System;

namespace GripTimeline
{
    public enum Bar { Horizontal, Vertical }
    public enum Intent { None, Direct, Buffered }
    public enum Window { Closed, PoleExit, Upswing, ForwardCrest }
    public enum Stage { Idle, Attached, Released, FollowThrough }

    // PressSequence increments only on a fresh W/jump/dash/sprint press.
    // It survives render frames with no physics step, even if the key goes up.
    public readonly struct Controls
    {
        public readonly long PressSequence;
        public readonly bool Forward;

        public Controls(long pressSequence, bool forward)
        {
            PressSequence = pressSequence;
            Forward = forward;
        }
    }

    public readonly struct Snapshot
    {
        public readonly long Life, Tick;
        public readonly Stage Stage;
        public readonly Bar Bar;
        public readonly int Side;
        public readonly Pose Pose;

        internal Snapshot(long life, long tick, Stage stage, Bar bar, int side, Pose pose)
        {
            Life = life;
            Tick = tick;
            Stage = stage;
            Bar = bar;
            Side = side;
            Pose = pose;
        }

        // Presentation may retain this pair independently of the mutable owner.
        public Pose SampleFrom(in Snapshot previous, double alpha)
        {
            if (Life != previous.Life || Tick <= previous.Tick || Stage == Stage.Idle)
                return Pose;
            return Pose.Interpolate(previous.Pose, Pose, alpha);
        }
    }

    // One mutable value per player. Keep it in a field, never mutate a property copy.
    public struct Timeline
    {
        public const double TailSeconds = .36;
        public Snapshot Previous { get; private set; }
        public Snapshot Current { get; private set; }

        private long highWater, sequence, firstTick, releaseTick;
        private double secondsPerTick, entryPhase, travel;
        private Intent intent;
        private Pose departure;

        public bool Begin(long life, long tick, Bar bar, int side, Controls initial,
                          double fixedSeconds, double entryRadians = 0)
        {
            if (life <= highWater || tick < 0 || initial.PressSequence < 0 ||
                (bar != Bar.Horizontal && bar != Bar.Vertical) || (side != 1 && side != -1) ||
                !(fixedSeconds > 0 && fixedSeconds <= 1) || !double.IsFinite(entryRadians))
                return false;

            Reset();
            highWater = life;
            firstTick = tick;
            secondsPerTick = fixedSeconds;
            entryPhase = entryRadians % (2 * Math.PI);
            sequence = initial.PressSequence;
            intent = initial.Forward ? Intent.Direct : Intent.None;
            Previous = Current = new Snapshot(life, tick - 1, Stage.Attached, bar, side,
                Pose.Attached(entryPhase, bar, side, 0, 0));
            return true;
        }

        // Pure look-ahead for the owner's choice of window and ETA.
        public readonly Intent Preview(Controls input)
        {
            if (Current.Stage != Stage.Attached || input.PressSequence < sequence) return Intent.None;
            if (input.PressSequence > sequence || intent == Intent.Buffered) return Intent.Buffered;
            return input.Forward ? intent : Intent.None;
        }

        // The caller supplies the swept window after its own geometry and safety checks.
        // A release event exists only on a successful step with fired != None.
        public bool Step(long life, long tick, Controls input, double travelledRadians,
                         double etaSeconds, Window window, out Intent fired)
        {
            fired = Intent.None;
            var before = Current;
            if (before.Stage != Stage.Attached || life != before.Life || tick <= before.Tick ||
                input.PressSequence < sequence || !double.IsFinite(travelledRadians) ||
                travelledRadians < travel || !double.IsFinite(etaSeconds) || etaSeconds < 0 ||
                (uint)window > (uint)Window.ForwardCrest) return false;

            intent = Preview(input);
            sequence = input.PressSequence;
            travel = travelledRadians;
            double age = (tick - firstTick + 1d) * secondsPerTick;
            double target = intent == Intent.None ? 0 : Pose.Smooth(1 - etaSeconds / .22);
            double limit = (before.Tick < 0 ? tick + 1d : tick - before.Tick) * secondsPerTick / .09;
            double drive = before.Pose.Extension;
            drive += Math.Clamp(target - drive, -limit, limit);
            var pose = Pose.Attached(entryPhase + travel, before.Bar, before.Side, age, drive);
            bool eligible = before.Bar == Bar.Vertical
                ? window == Window.PoleExit
                : window == Window.ForwardCrest || (intent == Intent.Direct && window == Window.Upswing);
            if (intent != Intent.None && eligible)
            {
                fired = intent;
                departure = pose;
                releaseTick = tick;
                pose = departure.Tail(0);
            }
            Publish(tick, fired == Intent.None ? Stage.Attached : Stage.Released, pose);
            return true;
        }

        // Called by the player even after leaving the swing state.
        public bool AdvanceAir(long life, long tick)
        {
            if (life != Current.Life || tick <= Current.Tick ||
                (Current.Stage != Stage.Released && Current.Stage != Stage.FollowThrough)) return false;
            double age = (tick - releaseTick) * secondsPerTick;
            if (age >= TailSeconds) Reset();
            else Publish(tick, Stage.FollowThrough, departure.Tail(age));
            return true;
        }

        private void Publish(long tick, Stage stage, Pose pose)
        {
            Previous = Current;
            Current = new Snapshot(Previous.Life, tick, stage, Previous.Bar, Previous.Side, pose);
        }

        public readonly Pose Sample(double alpha) => Current.SampleFrom(Previous, alpha);

        public bool Cancel(long life)
        {
            if (life != Current.Life || Current.Stage == Stage.Idle) return false;
            Reset();
            return true;
        }

        public void Reset()
        {
            // Keep the generation fence across respawns and late callbacks.
            long last = highWater;
            this = default;
            highWater = last;
        }
    }
}
