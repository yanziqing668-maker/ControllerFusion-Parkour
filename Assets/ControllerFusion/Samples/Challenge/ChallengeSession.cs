using System;

namespace ControllerFusion.Samples
{
    public readonly struct ChallengeSplit
    {
        public int Point { get; }
        public double CumulativeSeconds { get; }
        public double SegmentSeconds { get; }
        public double? DeltaSeconds { get; }

        internal ChallengeSplit(int point, double cumulative, double segment, double? delta)
        {
            Point = point;
            CumulativeSeconds = cumulative;
            SegmentSeconds = segment;
            DeltaSeconds = delta;
        }
    }

    public sealed class ChallengeSession
    {
        private readonly ChallengeRun run;
        private readonly string courseId;
        private readonly int courseRevision;
        private readonly double[] times;
        private ChallengeRecord comparison;

        public ChallengeRunPhase Phase => run.Phase;
        public int LastCheckpoint => run.LastCheckpoint;
        public int RetryCount => run.RetryCount;
        public ChallengeRecord Best { get; private set; }
        public ChallengeRecord LastResult { get; private set; }
        public bool IsPersonalBest { get; private set; }
        public int SplitCount => LastResult == null ? LastCheckpoint : times.Length;

        public ChallengeSession(string courseId, int courseRevision, int checkpointCount, ChallengeRecord best = null)
        {
            ChallengeRecord.ValidateCourse(courseId, courseRevision, checkpointCount);
            if (best != null && (best.CourseId != courseId || best.CourseRevision != courseRevision ||
                                 best.CheckpointCount != checkpointCount))
                throw new ArgumentException("Record belongs to a different course.", nameof(best));

            this.courseId = courseId;
            this.courseRevision = courseRevision;
            run = new ChallengeRun(checkpointCount);
            times = new double[checkpointCount + 1];
            Best = best;
        }

        public double GetElapsedSeconds(double now) => run.GetElapsedSeconds(now);
        public bool TryRetry(double now) => run.TryRetry(now);

        public bool TryStart(double now)
        {
            if (!run.TryStart(now))
                return false;
            comparison = Best;
            return true;
        }

        public bool TryPassCheckpoint(int checkpoint, double now)
        {
            if (!run.TryPassCheckpoint(checkpoint, now))
                return false;
            times[checkpoint - 1] = run.GetElapsedSeconds(now);
            return true;
        }

        public bool TryFinish(double now)
        {
            if (!run.TryFinish(now))
                return false;
            times[times.Length - 1] = run.GetElapsedSeconds(now);
            LastResult = new ChallengeRecord(courseId, courseRevision, RetryCount, times);
            IsPersonalBest = comparison == null || LastResult.TotalSeconds < comparison.TotalSeconds;
            if (IsPersonalBest)
                Best = LastResult;
            return true;
        }

        public bool TryRestart(double now)
        {
            if (!run.TryRestart(now))
                return false;
            LastResult = comparison = null;
            IsPersonalBest = false;
            return true;
        }

        public bool TryGetLatestSplit(out ChallengeSplit split) => TryGetSplit(SplitCount, out split);

        public bool TryGetSplit(int point, out ChallengeSplit split)
        {
            if (point < 1 || point > SplitCount)
            {
                split = default;
                return false;
            }

            int index = point - 1;
            double time = times[index];
            split = new ChallengeSplit(point, time, time - (index == 0 ? 0 : times[index - 1]),
                comparison == null ? (double?)null : time - comparison.CumulativeSeconds[index]);
            return true;
        }
    }
}
