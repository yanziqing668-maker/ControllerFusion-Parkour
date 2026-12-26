using System;

namespace ControllerFusion.Samples
{
    public enum ChallengeRunPhase
    {
        Ready,
        Running,
        Finished
    }

    public sealed class ChallengeRun
    {
        private readonly int checkpointCount;
        private double startedAt;
        private double lastEventAt;

        public ChallengeRunPhase Phase { get; private set; }
        public int LastCheckpoint { get; private set; }
        public int RetryCount { get; private set; }

        public ChallengeRun(int checkpointCount)
        {
            if (checkpointCount < 0)
                throw new ArgumentOutOfRangeException(nameof(checkpointCount));

            this.checkpointCount = checkpointCount;
        }

        public bool TryStart(double now)
        {
            if (Phase != ChallengeRunPhase.Ready || !IsFinite(now))
                return false;

            startedAt = lastEventAt = now;
            Phase = ChallengeRunPhase.Running;
            return true;
        }

        public bool TryPassCheckpoint(int checkpoint, double now)
        {
            if (!CanAdvance(now) || LastCheckpoint == checkpointCount || checkpoint != LastCheckpoint + 1)
                return false;

            LastCheckpoint = checkpoint;
            lastEventAt = now;
            return true;
        }

        public bool TryRetry(double now)
        {
            if (!CanAdvance(now) || RetryCount == int.MaxValue)
                return false;

            RetryCount++;
            lastEventAt = now;
            return true;
        }

        public bool TryFinish(double now)
        {
            if (!CanAdvance(now) || LastCheckpoint != checkpointCount)
                return false;

            lastEventAt = now;
            Phase = ChallengeRunPhase.Finished;
            return true;
        }

        public bool TryRestart(double now)
        {
            if (Phase == ChallengeRunPhase.Ready || !IsFinite(now) || now < lastEventAt)
                return false;

            Phase = ChallengeRunPhase.Ready;
            LastCheckpoint = RetryCount = 0;
            startedAt = lastEventAt = 0;
            return true;
        }

        // Queries never advance the event clock.
        public double GetElapsedSeconds(double now)
        {
            if (Phase == ChallengeRunPhase.Running && CanAdvance(now))
                return now - startedAt;

            return lastEventAt - startedAt;
        }

        private bool CanAdvance(double now)
        {
            return Phase == ChallengeRunPhase.Running && now >= lastEventAt && IsFinite(now - startedAt);
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
