using System;

namespace ControllerFusion.Samples
{
    public enum SprintResult { Incomplete, First, Improved, Tied, Slower }

    public sealed partial class SprintBest
    {
        public readonly ChallengeRecord Record;
        public readonly ChallengeGhost Ghost;
        public readonly bool HasYaw;
        public readonly System.Collections.Generic.IReadOnlyList<SprintEvent> Events;
        internal SprintBest(ChallengeRecord record, ChallengeGhost ghost, bool yaw, SprintEvent[] events)
        {
            Record = record; Ghost = ghost; HasYaw = yaw;
            Events = Array.AsReadOnly((SprintEvent[])events.Clone());
        }
    }

    public sealed partial class SprintTrial
    {
        public SprintBest Best { get; private set; }
        public SprintResult Result { get; private set; }
        public ChallengeRecord Completed => status == SprintStatus.Finished ? trial.LastResult : null;
        private ChallengeRecord comparison;

        public double? SegmentDelta
        {
            get
            {
                var split = trial.LatestSplit;
                if (!split.HasValue || comparison == null) return null;
                int i = split.Value.Point - 1;
                var times = comparison.CumulativeSeconds;
                return split.Value.SegmentSeconds - (times[i] - (i == 0 ? 0 : times[i - 1]));
            }
        }

        private void Complete()
        {
            var record = trial.LastResult;
            if (trial.IsPersonalBest)
            {
                if (trial.BestGhost == null) { Fail("Incomplete ghost"); return; }
                Result = Best == null ? SprintResult.First : SprintResult.Improved;
                Best = new SprintBest(record, trial.BestGhost, hasYaw, events);
            }
            else Result = record.TotalSeconds == comparison.TotalSeconds ? SprintResult.Tied : SprintResult.Slower;
            status = SprintStatus.Finished;
        }
    }
}
