using System;
using System.Collections.Generic;
using System.Text;

namespace ControllerFusion.Samples
{
    public sealed class ChallengeRecord
    {
        internal const int MaxPoints = 65536;
        internal const int MaxIdBytes = 4096;
        internal static readonly Encoding Utf8 = new UTF8Encoding(false, true);

        public string CourseId { get; }
        public int CourseRevision { get; }
        public int RetryCount { get; }
        public IReadOnlyList<double> CumulativeSeconds { get; }
        public int CheckpointCount => CumulativeSeconds.Count - 1;
        public double TotalSeconds => CumulativeSeconds[CheckpointCount];

        internal static void ValidateCourse(string courseId, int courseRevision, int checkpointCount)
        {
            if (string.IsNullOrWhiteSpace(courseId) || courseId.Length > MaxIdBytes ||
                Utf8.GetByteCount(courseId) > MaxIdBytes)
                throw new ArgumentException("Invalid course ID.", nameof(courseId));
            if (courseRevision < 0)
                throw new ArgumentOutOfRangeException(nameof(courseRevision));
            if (checkpointCount < 0 || checkpointCount >= MaxPoints)
                throw new ArgumentOutOfRangeException(nameof(checkpointCount));
        }

        public ChallengeRecord(string courseId, int courseRevision, int retryCount, double[] cumulativeSeconds)
        {
            if (cumulativeSeconds == null)
                throw new ArgumentNullException(nameof(cumulativeSeconds));
            ValidateCourse(courseId, courseRevision, cumulativeSeconds.Length - 1);
            if (retryCount < 0)
                throw new ArgumentOutOfRangeException(nameof(retryCount));

            var times = (double[])cumulativeSeconds.Clone();
            double previous = 0;
            foreach (double time in times)
            {
                if (!double.IsFinite(time) || time < previous)
                    throw new ArgumentException("Invalid cumulative time.", nameof(cumulativeSeconds));
                previous = time;
            }

            CourseId = courseId;
            CourseRevision = courseRevision;
            RetryCount = retryCount;
            CumulativeSeconds = Array.AsReadOnly(times);
        }
    }
}
