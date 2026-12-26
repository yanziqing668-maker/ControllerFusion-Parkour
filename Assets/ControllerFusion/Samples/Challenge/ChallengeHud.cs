using System;
using System.Globalization;

namespace ControllerFusion.Samples
{
    public sealed partial class ChallengeRace
    {
        public event Action<int> GatePassed;
        public event Action Finished, NewBest, SaveNeeded;
        public bool Dirty { get; private set; }
        public ChallengeHud Hud => new ChallengeHud(this, trial);

        private void Notify(int count)
        {
            bool finished = Phase == ChallengeRunPhase.Finished;
            bool improved = finished && trial.IsPersonalBest;
            bool changed = improved && !Dirty;
            Dirty |= improved;
            int end = trial.NextGateIndex;
            for (int i = end - count; i < end; i++) GatePassed?.Invoke(i);
            if (finished) Finished?.Invoke();
            if (improved) NewBest?.Invoke();
            if (changed) SaveNeeded?.Invoke();
        }
    }

    public readonly struct ChallengeHud
    {
        public readonly ChallengeRunPhase Phase;
        public readonly bool Paused, PersonalBest, Dirty;
        public readonly int NextGate, Restarts;
        public readonly double Seconds;
        public readonly double? BestSeconds, ResultSeconds;
        public readonly ChallengeSplit? Split;
        public readonly OpponentState Opponent;

        internal ChallengeHud(ChallengeRace race, ChallengeTrial trial)
        {
            Phase = race.Phase;
            Paused = race.Paused;
            PersonalBest = trial.IsPersonalBest;
            Dirty = race.Dirty;
            NextGate = trial.NextGateIndex;
            Restarts = race.Restarts;
            Seconds = race.Seconds;
            BestSeconds = race.Best?.TotalSeconds;
            ResultSeconds = race.Result?.TotalSeconds;
            Split = trial.LatestSplit;
            Opponent = race.Opponent(out _);
        }
    }

    // One cache per label.
    public sealed class ChallengeTimeText
    {
        private readonly bool signed;
        private long? previous;
        private string text = "--";
        public ChallengeTimeText(bool signed = false) => this.signed = signed;

        public string Show(double? seconds)
        {
            long? ms = Milliseconds(seconds);
            if (ms != previous)
            {
                previous = ms;
                text = Render(ms, signed);
            }
            return text;
        }

        public static string Format(double? seconds, bool signed = false) =>
            Render(Milliseconds(seconds), signed);

        private static long? Milliseconds(double? seconds) =>
            seconds.HasValue && Math.Abs(seconds.Value) < 9e15
                ? (long?)Math.Round(seconds.Value * 1000, MidpointRounding.AwayFromZero) : null;

        private static string Render(long? value, bool signed)
        {
            if (!value.HasValue) return "--";
            long ms = Math.Abs(value.Value);
            string prefix = value < 0 ? "-" : signed && value > 0 ? "+" : "";
            return string.Format(CultureInfo.InvariantCulture, "{0}{1:D2}:{2:D2}:{3:D2}.{4:D3}",
                prefix, ms / 3600000, ms / 60000 % 60, ms / 1000 % 60, ms % 1000);
        }
    }
}
