using System;
using NUnit.Framework;

namespace ControllerFusion.Samples
{
    public class ChallengeCourseTests
    {
        private static ChallengeGate Gate(double x) => new ChallengeGate(x, 0, 0, 2, 0, 1, 1);

        [Test]
        public void DirectionEdgesAndRepeatedSamples()
        {
            var course = new ChallengeCourse(new[] { Gate(0), Gate(2) }, new ChallengeSession("a", 1, 0));
            Assert.Zero(course.Sample(1, 0, 0, 0));
            Assert.Zero(course.Sample(-1, 0, 0, 1));
            Assert.Zero(course.Sample(0, 1.01, 0, 2));
            course.Sample(-1, 0, 0, 3);
            Assert.Zero(course.Sample(0, 0, -1.01, 4));
            course.Sample(-1, 0, 0, 5);
            Assert.AreEqual(1, course.Sample(0, 1, -1, 6));
            Assert.Zero(course.Sample(0, 1, -1, 6));
            course.Sample(-1, 0, 0, 7);
            Assert.Zero(course.Sample(0, 0, 0, 8));
            Assert.AreEqual(1, course.NextGateIndex);
        }

        [Test]
        public void DiagonalGateUsesIntersectionInsideRectangle()
        {
            var gate = new ChallengeGate(1, 2, 3, 3, 4, 1, 1);
            var course = new ChallengeCourse(new[] { gate, Gate(10) }, new ChallengeSession("a", 1, 0));
            course.Sample(-2, -2, -1, 0);
            Assert.AreEqual(1, course.Sample(4, 6, 7, 10));
            course.Sample(10, 0, 0, 12);
            Assert.AreEqual(7, course.LatestSplit.Value.SegmentSeconds);
        }

        [Test]
        public void NoRetroactiveCreditOrSkipping()
        {
            var course = new ChallengeCourse(new[] { Gate(2), Gate(1), Gate(3) }, new ChallengeSession("a", 1, 1));
            course.Sample(0, 0, 0, 0);
            Assert.AreEqual(1, course.Sample(4, 0, 0, 4));
            Assert.IsNull(course.LatestSplit);
            course.Sample(2, 0, 0, 5);
            Assert.Zero(course.Sample(4, 0, 0, 6));
            course.Sample(0, 0, 0, 7);
            Assert.AreEqual(2, course.Sample(4, 0, 0, 11));
        }

        [Test]
        public void ResetTeleportFinishAndRecordRoundTrip()
        {
            var session = new ChallengeSession("a", 1, 1);
            var course = new ChallengeCourse(new[] { Gate(0), Gate(2), Gate(5) }, session);
            course.Sample(-1, 0, 0, 10);
            course.Sample(3, 0, 0, 14);
            Assert.AreEqual(2, course.LatestSplit.Value.SegmentSeconds);
            course.Reset();
            Assert.IsNull(course.LatestSplit);
            Assert.Zero(course.Sample(9, 0, 0, 0));
            course.Sample(-1, 0, 0, 1);
            Assert.AreEqual(3, course.Sample(9, 0, 0, 11));
            Assert.AreEqual(3, course.LatestSplit.Value.SegmentSeconds, 1e-12);
            Assert.AreEqual(5, session.Best.TotalSeconds, 1e-12);
            course.Sample(-1, 0, 0, 12);
            Assert.Zero(course.Sample(9, 0, 0, 13));
            course.Reset();
            course.Sample(-1, 0, 0, 0);
            course.Sample(9, 0, 0, 20);
            Assert.IsFalse(session.IsPersonalBest);
            Assert.AreEqual(5, course.LatestSplit.Value.DeltaSeconds.Value, 1e-12);
            Assert.IsTrue(ChallengeRecordCodec.TryDecode(ChallengeRecordCodec.Encode(session.Best),
                "a", 1, 1, out var decoded));
            CollectionAssert.AreEqual(session.Best.CumulativeSeconds, decoded.CumulativeSeconds);
        }

        [Test]
        public void InvalidInputsLeavePreviousPositionAndClockIntact()
        {
            var session = new ChallengeSession("a", 1, 0);
            Assert.Throws<ArgumentException>(() => new ChallengeGate(0, 0, 0, 0, 0, 1, 1));
            Assert.Throws<ArgumentException>(() => new ChallengeGate(0, 0, 0, 1, 0, 0, 1));
            Assert.Throws<ArgumentException>(() => Gate(double.NaN));
            Assert.Throws<ArgumentException>(() => new ChallengeCourse(new[] { default, Gate(1) }, session));
            var course = new ChallengeCourse(new[] { Gate(0), Gate(2) }, session);
            course.Sample(-1, 0, 0, 2);
            course.Sample(3, 0, 0, 1);
            course.Sample(3, double.NaN, 0, 10);
            course.Sample(3, 0, 0, double.PositiveInfinity);
            Assert.Zero(course.PassedCount);
            Assert.AreEqual(2, course.Sample(3, 0, 0, 6));
            Assert.AreEqual(2, session.Best.TotalSeconds);
        }

        [Test]
        public void RejectedCheckpointDoesNotAdvanceCourse()
        {
            var course = new ChallengeCourse(new[] { Gate(0), Gate(1), Gate(2) }, new ChallengeSession("a", 1, 0));
            course.Sample(-1, 0, 0, 0);
            Assert.AreEqual(1, course.Sample(3, 0, 0, 4));
            Assert.AreEqual(1, course.NextGateIndex);
        }

        [Test]
        public void StraightPathsAgreeAcrossSampleRates()
        {
            var random = new Random(303);
            for (int trial = 0; trial < 100; trial++)
            {
                var gates = new ChallengeGate[8];
                double slope = random.NextDouble() * 2 - 1;
                for (int i = 0; i < gates.Length; i++)
                {
                    double x = i + random.NextDouble();
                    gates[i] = new ChallengeGate(x, x / 2, slope * x, 1, slope, 1, 1);
                }

                ChallengeRecord Run(int steps)
                {
                    var session = new ChallengeSession("a", 1, gates.Length - 2);
                    var course = new ChallengeCourse(gates, session);
                    for (int i = 0; i <= steps; i++)
                    {
                        double x = -1 + 10.0 * i / steps;
                        course.Sample(x, x / 2, slope * x, 10 + x * 3);
                    }
                    Assert.AreEqual(gates.Length, course.PassedCount);
                    return session.Best;
                }

                Assert.That(Run(1).CumulativeSeconds, Is.EqualTo(Run(173).CumulativeSeconds).Within(1e-10));
            }
        }
    }
}
