using System;
using NUnit.Framework;

namespace ControllerFusion.Samples
{
    public class ChallengeRunTests
    {
        [Test]
        public void NegativeCountIsRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new ChallengeRun(-1));
        }

        [Test]
        public void ReadyRequiresStart()
        {
            var run = new ChallengeRun(1);
            Assert.IsFalse(run.TryRetry(9));
            Assert.IsFalse(run.TryPassCheckpoint(1, 9));
            Assert.IsFalse(run.TryFinish(9));
            Assert.IsFalse(run.TryRestart(9));
            Assert.AreEqual(ChallengeRunPhase.Ready, run.Phase);
            Assert.AreEqual(0, run.GetElapsedSeconds(9));
            Assert.IsTrue(run.TryStart(1));
            Assert.AreEqual(0, run.LastCheckpoint);
            Assert.AreEqual(0, run.RetryCount);
        }

        [Test]
        public void InvalidEventsDoNotAdvanceProgressOrTime()
        {
            var run = new ChallengeRun(2);
            Assert.IsTrue(run.TryStart(2));
            Assert.IsFalse(run.TryStart(10));
            Assert.IsFalse(run.TryPassCheckpoint(0, 10));
            Assert.IsFalse(run.TryPassCheckpoint(2, 10));
            Assert.IsTrue(run.TryPassCheckpoint(1, 3));
            Assert.IsFalse(run.TryPassCheckpoint(1, 10));
            Assert.IsFalse(run.TryFinish(10));
            Assert.AreEqual(ChallengeRunPhase.Running, run.Phase);
            Assert.AreEqual(1, run.LastCheckpoint);
            Assert.IsTrue(run.TryPassCheckpoint(2, 3));
            Assert.IsFalse(run.TryPassCheckpoint(3, 3));
            Assert.IsTrue(run.TryFinish(3));
            Assert.AreEqual(1, run.GetElapsedSeconds(20));
        }

        [Test]
        public void FallsPreserveStartTimeAndLatestRespawnPoint()
        {
            var run = new ChallengeRun(1);
            Assert.IsTrue(run.TryStart(1.25));
            Assert.IsTrue(run.TryRetry(2));
            Assert.AreEqual(0, run.LastCheckpoint);
            Assert.AreEqual(1, run.RetryCount);
            Assert.IsTrue(run.TryPassCheckpoint(1, 4));
            Assert.IsTrue(run.TryRetry(5));
            Assert.IsTrue(run.TryRetry(5));
            Assert.AreEqual(1, run.LastCheckpoint);
            Assert.AreEqual(3, run.RetryCount);
            Assert.AreEqual(4.75, run.GetElapsedSeconds(6));
            Assert.IsTrue(run.TryFinish(7));
            Assert.AreEqual(5.75, run.GetElapsedSeconds(8));
        }

        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        [TestCase(double.NegativeInfinity)]
        public void NonFiniteTimesAreRejected(double time)
        {
            var run = new ChallengeRun(1);
            Assert.IsFalse(run.TryStart(time));
            Assert.IsTrue(run.TryStart(1));
            CheckInvalidTime(run, time);
        }

        [Test]
        public void BackwardTimesAreRejectedEvenAfterRetry()
        {
            var run = new ChallengeRun(1);
            Assert.IsTrue(run.TryStart(1));
            CheckInvalidTime(run, 2);
        }

        private static void CheckInvalidTime(ChallengeRun run, double time)
        {
            Assert.IsTrue(run.TryRetry(3));
            Assert.IsFalse(run.TryPassCheckpoint(1, time));
            Assert.IsFalse(run.TryRetry(time));
            Assert.IsFalse(run.TryRestart(time));
            Assert.AreEqual(2, run.GetElapsedSeconds(time));
            Assert.AreEqual(1, run.RetryCount);
            Assert.IsTrue(run.TryPassCheckpoint(1, 4));
            Assert.IsFalse(run.TryFinish(time));
            Assert.IsTrue(run.TryFinish(4));
            Assert.IsFalse(run.TryRestart(time));
            Assert.AreEqual(3, run.GetElapsedSeconds(time));
        }

        [Test]
        public void EmptyCourseAllowsImmediateFinishAndLocksResult()
        {
            var run = new ChallengeRun(0);
            Assert.IsTrue(run.TryStart(5));
            Assert.AreEqual(3, run.GetElapsedSeconds(8));
            Assert.IsTrue(run.TryFinish(5));
            Assert.IsFalse(run.TryFinish(5));
            Assert.IsFalse(run.TryFinish(10));
            Assert.IsFalse(run.TryStart(10));
            Assert.IsFalse(run.TryRetry(10));
            Assert.AreEqual(ChallengeRunPhase.Finished, run.Phase);
            Assert.AreEqual(0, run.GetElapsedSeconds(10));
            Assert.AreEqual(0, run.RetryCount);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void RestartClearsRecordsAndAllowsNewClock(bool finish)
        {
            var run = new ChallengeRun(1);
            Assert.IsTrue(run.TryStart(10));
            Assert.IsTrue(run.TryPassCheckpoint(1, 11));
            Assert.IsTrue(run.TryRetry(12));
            if (finish)
                Assert.IsTrue(run.TryFinish(13));

            Assert.IsTrue(run.TryRestart(13));
            Assert.AreEqual(ChallengeRunPhase.Ready, run.Phase);
            Assert.AreEqual(0, run.LastCheckpoint);
            Assert.AreEqual(0, run.RetryCount);
            Assert.AreEqual(0, run.GetElapsedSeconds(14));
            Assert.IsTrue(run.TryStart(0));
            Assert.IsFalse(run.TryFinish(1));
        }
    }
}
