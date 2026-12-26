using System;

namespace ControllerFusion.Samples
{
    public readonly struct SprintEvent
    {
        public readonly SprintAction Action;
        public readonly double Seconds;
        internal SprintEvent(SprintAction action, double seconds) { Action = action; Seconds = seconds; }
    }

    public sealed class SprintTrialReplay
    {
        private readonly ChallengeReplay player;
        private readonly double start, end;
        public readonly SprintBest Source;
        public double Seconds => player.Seconds;
        public bool Playing => player.Playing;
        public ChallengeGhost.Pose Pose => player.Pose;
        public double? Yaw => Source.HasYaw ? Pose.Yaw : (double?)null;

        // Segment zero selects the whole run. Seek uses absolute race seconds.
        public SprintTrialReplay(SprintBest source, int segment = 0)
        {
            Source = source ?? throw new ArgumentNullException(nameof(source));
            var times = source.Record.CumulativeSeconds;
            if (segment < 0 || segment > times.Count) throw new ArgumentOutOfRangeException(nameof(segment));
            start = segment <= 1 ? 0 : times[segment - 2];
            end = segment == 0 ? source.Record.TotalSeconds : times[segment - 1];
            player = new ChallengeReplay(source.Ghost);
            Restart();
        }

        public void Restart() { Pause(); Seek(start); }
        public void Pause() => player.Pause();
        public void Play() { if (Seconds >= end) Restart(); player.Play(); }
        public void Seek(double seconds)
        {
            if (!double.IsFinite(seconds)) return;
            player.Seek(Math.Max(start, Math.Min(end, seconds)));
            if (Seconds >= end) Pause();
        }
        public void Advance(double delta)
        {
            if (Playing && double.IsFinite(delta) && delta > 0) Seek(Seconds + Math.Min(delta, end));
        }
    }
}
