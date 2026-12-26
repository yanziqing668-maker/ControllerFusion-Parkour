using System;
using Pose = ControllerFusion.Samples.ChallengeGhost.Pose;

namespace ControllerFusion.Samples
{
    public sealed class ChallengeTrial
    {
        private readonly ChallengeSession session;
        private readonly ChallengeCourse course;
        private readonly ChallengeGhostRecorder recorder;
        private Pose previous;
        private double lastSeconds;
        private bool positioned, recording;

        public ChallengeRunPhase Phase => session.Phase;
        public int NextGateIndex => course.NextGateIndex;
        public double ElapsedSeconds => session.GetElapsedSeconds(lastSeconds);
        public ChallengeSplit? LatestSplit => course.LatestSplit;
        public ChallengeRecord Best => session.Best;
        public ChallengeGhost BestGhost { get; private set; }
        public ChallengeRecord LastResult => session.LastResult;
        public bool IsPersonalBest => session.IsPersonalBest;

        public ChallengeTrial(string courseId, int courseRevision, ChallengeGate[] gates,
            ChallengeRecord best = null, ChallengeGhost bestGhost = null)
        {
            if (gates == null) throw new ArgumentNullException(nameof(gates));
            session = new ChallengeSession(courseId, courseRevision, gates.Length - 2, best);
            course = new ChallengeCourse(gates, session);
            if (bestGhost != null && (best == null || bestGhost.CourseId != courseId ||
                bestGhost.CourseRevision != courseRevision || bestGhost.TotalSeconds != best.TotalSeconds))
                throw new ArgumentException("Ghost does not match best record.", nameof(bestGhost));
            BestGhost = bestGhost;
            recorder = new ChallengeGhostRecorder(courseId, courseRevision);
        }

        public void Reset()
        {
            course.Reset();
            recorder.Reset();
            positioned = recording = false;
            lastSeconds = 0;
        }

        private bool Record(double time, Pose pose) =>
            recorder.TrySample(time, pose.X, pose.Y, pose.Z, pose.Yaw);

        // Returns the number of gates accepted. Ignore invalid or stale frames atomically.
        public int Sample(double x, double y, double z, double yaw, double seconds)
        {
            if (Phase == ChallengeRunPhase.Finished || !double.IsFinite(x) || !double.IsFinite(y) ||
                !double.IsFinite(z) || !double.IsFinite(yaw) || !double.IsFinite(seconds) ||
                (Phase == ChallengeRunPhase.Running && !double.IsFinite(seconds - course.StartedAt)) ||
                (positioned && (seconds <= lastSeconds || !double.IsFinite(seconds - lastSeconds))))
                return 0;

            var current = new Pose(x, y, z, Pose.Wrap(yaw));
            bool ready = Phase == ChallengeRunPhase.Ready;
            int passed = course.Sample(x, y, z, seconds);
            lastSeconds = seconds;
            positioned = true;

            // Clip both ends against the original segment, even when all gates pass at once.
            bool started = ready && passed > 0;
            if (started)
                recording = Record(0, previous.To(current, course.StartFraction));

            if (Phase == ChallengeRunPhase.Finished)
            {
                if (IsPersonalBest)
                {
                    BestGhost = null;
                    if (recording && Record(LastResult.TotalSeconds, previous.To(current, course.FinishFraction))
                        && recorder.TryComplete(LastResult, out var ghost))
                        BestGhost = ghost;
                }
            }
            else if (recording && !(started && course.StartFraction == 1))
                recording = Record(ElapsedSeconds, current);

            previous = current;
            return passed;
        }
    }
}
