using System;
using Pose = ControllerFusion.Samples.ChallengeGhost.Pose;

namespace ControllerFusion.Samples
{
    public sealed class ChallengeGhostRecorder
    {
        private readonly string courseId;
        private readonly int revision;
        private readonly Pose[] frames = new Pose[ChallengeGhost.MaxFrames];
        private int count;
        private double lastTime;
        private Pose last;

        public ChallengeGhostRecorder(string courseId, int courseRevision)
        {
            ChallengeRecord.ValidateCourse(courseId, courseRevision, 0);
            this.courseId = courseId;
            revision = courseRevision;
        }

        public void Reset() => count = 0;

        internal static bool ValidCoordinate(double value) => Math.Abs(value) <= float.MaxValue;

        public bool TrySample(double seconds, double x, double y, double z, double yaw)
        {
            if (!double.IsFinite(seconds) || seconds > ChallengeGhost.MaxSeconds ||
                (count == 0 ? seconds != 0 : seconds <= lastTime) ||
                !ValidCoordinate(x) || !ValidCoordinate(y) || !ValidCoordinate(z) ||
                !double.IsFinite(yaw)) return false;

            var next = new Pose(x, y, z, Pose.Wrap(yaw));
            if (count == 0) frames[count++] = next;
            while (count / (double)ChallengeGhost.Rate <= seconds)
            {
                double tick = count / (double)ChallengeGhost.Rate;
                frames[count++] = last.To(next, (tick - lastTime) / (seconds - lastTime));
            }
            last = next;
            lastTime = seconds;
            return true;
        }

        public bool TryComplete(ChallengeRecord record, out ChallengeGhost ghost)
        {
            ghost = null;
            if (count == 0 || record == null || record.CourseId != courseId ||
                record.CourseRevision != revision || record.TotalSeconds != lastTime) return false;

            int length = count;
            if ((count - 1) / (double)ChallengeGhost.Rate < lastTime) frames[length++] = last;
            ghost = new ChallengeGhost(record, frames.AsSpan(0, length));
            return true;
        }
    }
}
