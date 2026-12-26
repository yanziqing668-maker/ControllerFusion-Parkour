using System;

namespace ControllerFusion.FlowCore
{
    public enum TransitionStage { Idle, Entering, Holding, Exiting, Finished }

    [Flags]
    public enum TransitionEvent
    {
        None = 0, Started = 1, Reentered = 2, Full = 4, Releasing = 8,
        Interrupted = 16, Finished = 32, Replaced = 64
    }

    public readonly struct TransitionTiming
    {
        public readonly double FadeIn, ReleaseAt, FadeOut, Interrupt, Playback;
        public readonly bool StateDriven;

        public TransitionTiming(double fadeIn, double releaseAt, double fadeOut, double interrupt,
            double playback, bool stateDriven = false)
        {
            FadeIn = fadeIn;
            ReleaseAt = releaseAt;
            FadeOut = fadeOut;
            Interrupt = interrupt;
            Playback = playback;
            StateDriven = stateDriven;
        }

        internal bool Valid => Positive(FadeIn) && Positive(FadeOut) && Positive(Interrupt) &&
            Positive(Playback) && ReleaseAt >= 0 && ReleaseAt < double.MaxValue;
        private static bool Positive(double t) => t > 0 && t < double.MaxValue;
    }

    public readonly struct TransitionSample
    {
        public readonly int Action;
        public readonly TransitionStage Stage;
        public readonly TransitionEvent Events;
        public readonly float PreviousPhase, Phase, Attack, Release;

        internal TransitionSample(int action, TransitionStage stage, TransitionEvent events,
            float previous, float phase, float attack, float release)
        {
            Action = action;
            Stage = stage;
            Events = events;
            PreviousPhase = previous;
            Phase = phase;
            Attack = attack;
            Release = release;
        }

        public bool Crossed(float marker) => Stage != TransitionStage.Idle && marker <= Phase &&
            (marker > PreviousPhase || (marker == 0 && (Events & TransitionEvent.Started) != 0));
    }

    // The owner samples its own curves. Attack freezes at the exact release boundary.
    public sealed class TransitionClock
    {
        private TransitionTiming timing;
        private TransitionEvent pending;
        private TransitionStage stage;
        private double age, attackAge, releaseAge, releaseDuration;
        private bool interrupted;
        private int action;

        public void Clear()
        {
            stage = TransitionStage.Idle;
            action = 0;
            pending = TransitionEvent.None;
            age = attackAge = releaseAge = releaseDuration = 0;
            interrupted = false;
        }

        public bool Play(int id, in TransitionTiming settings)
        {
            if (id <= 0 || !settings.Valid) return false;
            bool active = stage != TransitionStage.Idle && stage != TransitionStage.Finished;
            pending = TransitionEvent.Started;
            if (active) pending |= id == action ? TransitionEvent.Reentered : TransitionEvent.Replaced;
            action = id;
            timing = settings;
            age = attackAge = releaseAge = releaseDuration = 0;
            interrupted = false;
            stage = TransitionStage.Entering;
            return true;
        }

        private static float Unit(double t, double duration) => (float)Math.Min(1, t / duration);

        // Repeated 1/hz steps can miss an exact boundary by a few ulps.
        private static bool Reached(double elapsed, double boundary) =>
            elapsed >= boundary || boundary - elapsed <= boundary * 1e-12;

        public TransitionSample Tick(double dt, bool active = true, bool interrupt = false)
        {
            if (stage == TransitionStage.Idle) return default;
            float previous = Unit(age, timing.Playback);
            var events = TransitionEvent.None;
            if (stage != TransitionStage.Finished && dt >= 0 && !double.IsInfinity(dt))
            {
                events = pending;
                pending = TransitionEvent.None;
                double remaining = dt;
                if (stage != TransitionStage.Exiting)
                {
                    double untilExit = interrupt || !active ? 0 :
                        timing.StateDriven ? double.PositiveInfinity : Math.Max(0, timing.ReleaseAt - age);
                    double step = Math.Min(remaining, untilExit);
                    age += step;
                    attackAge = age;
                    remaining -= step;
                    if (stage == TransitionStage.Entering && Reached(age, timing.FadeIn))
                    {
                        stage = TransitionStage.Holding;
                        events |= TransitionEvent.Full;
                    }
                    if (step >= untilExit || (!timing.StateDriven && Reached(age, timing.ReleaseAt)))
                    {
                        stage = TransitionStage.Exiting;
                        releaseDuration = timing.FadeOut;
                        events |= TransitionEvent.Releasing;
                    }
                }
                if (stage == TransitionStage.Exiting)
                {
                    if (interrupt && !interrupted)
                    {
                        // Preserve the current curve coordinate when shortening a normal exit.
                        double fraction = releaseAge / releaseDuration;
                        releaseDuration = Math.Min(timing.Interrupt, releaseDuration);
                        releaseAge = fraction * releaseDuration;
                        interrupted = true;
                        events |= TransitionEvent.Interrupted;
                    }
                    double step = Math.Min(remaining, releaseDuration - releaseAge);
                    age += step;
                    releaseAge += step;
                    if (Reached(releaseAge, releaseDuration))
                    {
                        releaseAge = releaseDuration;
                        stage = TransitionStage.Finished;
                        events |= TransitionEvent.Finished;
                    }
                }
            }
            return new TransitionSample(action, stage, events, previous, Unit(age, timing.Playback),
                Unit(attackAge, timing.FadeIn), releaseDuration > 0 ? Unit(releaseAge, releaseDuration) : 0);
        }
    }

    public readonly struct ContactWindow
    {
        public readonly float Start, Full, Release, End;
        public ContactWindow(float start, float full, float release, float end)
        {
            Start = start;
            Full = full;
            Release = release;
            End = end;
        }

        public bool Valid => 0 <= Start && Start < Full && Full <= Release && Release < End && End <= 1;

        private static float Smooth(float t) => t * t * (3 - 2 * t);

        public float Weight(float phase)
        {
            if (!Valid || !(phase > Start && phase < End)) return 0;
            if (phase < Full) return Smooth((phase - Start) / (Full - Start));
            if (phase <= Release) return 1;
            return 1 - Smooth((phase - Release) / (End - Release));
        }
    }
}
