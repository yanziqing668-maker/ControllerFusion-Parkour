using System;
using NUnit.Framework;

namespace ControllerFusion.Samples
{
    public class ChallengeTrialTests
    {
        private static ChallengeGate Gate(double x) => new ChallengeGate(x, 0, 0, 1, 0, 10, 10);
        private static ChallengeTrial Trial(ChallengeRecord best = null, ChallengeGhost ghost = null) =>
            new ChallengeTrial("A", 1, new[] { Gate(0), Gate(1), Gate(2) }, best, ghost);

        private static void Finish(ChallengeTrial trial, double duration)
        {
            trial.Sample(-1, -1, -1, 350, 0);
            Assert.AreEqual(3, trial.Sample(3, 3, 3, 10, duration * 2));
        }

        [Test]
        public void SingleFrameClipsBothEndsAndWrapsYaw()
        {
            var trial = Trial();
            Finish(trial, 1.03125);
            Assert.AreEqual(ChallengeRunPhase.Finished, trial.Phase);
            Assert.AreEqual(3, trial.NextGateIndex);
            Assert.AreEqual(1.03125, trial.ElapsedSeconds);
            Assert.AreEqual(0.515625, trial.LatestSplit.Value.SegmentSeconds);
            Assert.IsTrue(trial.IsPersonalBest);
            Assert.AreSame(trial.LastResult, trial.Best);
            var ghost = trial.BestGhost;
            Assert.AreEqual(22, ghost.FrameCount);
            var start = ghost.Sample(0);
            var end = ghost.Sample(ghost.TotalSeconds);
            Assert.AreEqual(0, start.X);
            Assert.AreEqual(355, start.Yaw);
            Assert.AreEqual(2, end.X);
            Assert.AreEqual(2, end.Y);
            Assert.AreEqual(2, end.Z);
            Assert.AreEqual(5, end.Yaw);
        }

        [Test]
        public void ResetSlowerAndFasterRunsKeepPairs()
        {
            var trial = Trial();
            Finish(trial, 2);
            var best = trial.Best;
            var ghost = trial.BestGhost;
            trial.Reset();
            Assert.IsNull(trial.LastResult);
            Assert.IsNull(trial.LatestSplit);
            Assert.IsFalse(trial.IsPersonalBest);
            Assert.AreEqual(0, trial.ElapsedSeconds);
            Finish(trial, 4);
            Assert.IsFalse(trial.IsPersonalBest);
            Assert.AreSame(best, trial.Best);
            Assert.AreSame(ghost, trial.BestGhost);
            Assert.AreEqual(2, trial.LatestSplit.Value.DeltaSeconds);
            trial.Reset();
            Finish(trial, 1);
            Assert.IsTrue(trial.IsPersonalBest);
            Assert.AreEqual(1, trial.BestGhost.TotalSeconds);
            Assert.AreEqual(1, trial.Best.TotalSeconds);
            var withoutGhost = Trial(best);
            Finish(withoutGhost, 3);
            Assert.IsNull(withoutGhost.BestGhost);
        }

        [Test]
        public void InvalidFramesAndTeleportDoNotConnectSegments()
        {
            var trial = Trial();
            trial.Sample(-1, 0, 0, 0, 9);
            trial.Sample(0, 0, 0, 0, 10);
            trial.Sample(3, 0, 0, 0, 9);
            trial.Sample(3, 0, 0, 0, 10);
            trial.Sample(3, 0, 0, double.NaN, 11);
            trial.Sample(3, 0, 0, 0, double.PositiveInfinity);
            trial.Sample(double.NaN, 0, 0, 0, 12);
            Assert.AreEqual(1, trial.NextGateIndex);
            trial.Sample(1, 0, 0, 0, 11);
            Assert.AreEqual(1, trial.ElapsedSeconds);
            Assert.AreEqual(1, trial.LatestSplit.Value.Point);
            trial.Reset();
            trial.Sample(3, 0, 0, 0, 0);
            Assert.AreEqual(ChallengeRunPhase.Ready, trial.Phase);
            Assert.AreEqual(0, trial.NextGateIndex);
            trial.Reset();
            Finish(trial, 2);
            Assert.AreEqual(355, trial.BestGhost.Sample(0).Yaw);
        }

        [Test]
        public void OverflowingElapsedTimeDoesNotAdvanceFrame()
        {
            var trial = Trial();
            trial.Sample(-1, 0, 0, 0, -double.MaxValue);
            trial.Sample(0, 0, 0, 0, -1e308);
            trial.Sample(1, 0, 0, 0, 0);
            trial.Sample(2, 0, 0, 0, 1e308);
            Assert.AreEqual(1e308, trial.ElapsedSeconds);
            Assert.AreEqual(1, trial.Sample(2, 0, 0, 0, 1));
        }

        [Test]
        public void TimeoutPreservesTimingAndClipsBeforeCheckingLimit()
        {
            var trial = Trial();
            trial.Sample(-1, 0, 0, 0, -1);
            trial.Sample(0, 0, 0, 0, 0);
            trial.Sample(1, 0, 0, 0, 601);
            trial.Sample(2, 0, 0, 0, 602);
            Assert.AreEqual(602, trial.Best.TotalSeconds);
            Assert.IsNull(trial.BestGhost);
            trial.Reset();
            Finish(trial, 600);
            Assert.AreEqual(600, trial.BestGhost.TotalSeconds);
            trial.Reset();
            trial.Sample(-1, 0, 0, 0, -1);
            trial.Sample(0, 0, 0, 0, 0);
            trial.Sample(0.5, 1e40, 0, 0, 1);
            trial.Sample(1, 0, 0, 0, 2);
            trial.Sample(2, 0, 0, 0, 3);
            Assert.AreEqual(3, trial.Best.TotalSeconds);
            Assert.IsTrue(trial.IsPersonalBest);
            Assert.IsNull(trial.BestGhost);
        }

        [Test]
        public void CodecPairRoundTripAndTruncation()
        {
            var trial = Trial();
            Finish(trial, 2);
            var data = ChallengeRecordCodec.Encode(trial.Best);
            Assert.IsTrue(ChallengeRecordCodec.TryDecode(data, "A", 1, 1, out var record));
            var bytes = ChallengeGhostCodec.Encode(trial.BestGhost);
            Assert.IsTrue(ChallengeGhostCodec.TryDecode(bytes, record, out var ghost));
            var loaded = Trial(record, ghost);
            Assert.AreEqual(2, loaded.BestGhost.Sample(2).X);
            Assert.Throws<ArgumentException>(() => Trial(null, ghost));
            Finish(loaded, 1);
            Assert.Throws<ArgumentException>(() => Trial(loaded.Best, ghost));
            Assert.IsFalse(ChallengeGhostCodec.TryDecode(bytes, loaded.Best, out _));
            Array.Resize(ref bytes, bytes.Length - 1);
            Assert.IsFalse(ChallengeGhostCodec.TryDecode(bytes, record, out _));
            Array.Resize(ref data, data.Length - 1);
            Assert.IsFalse(ChallengeRecordCodec.TryDecode(data, "A", 1, 1, out _));
        }

        [Test]
        public void DenseAndSparseLinearMotionAgree()
        {
            var sparse = Trial();
            Finish(sparse, 2);
            var dense = Trial();
            var random = new Random(75143);
            for (double t = 0; t < 4; t += random.Next(1, 50) / 1000.0)
                dense.Sample(t - 1, t - 1, t - 1, 350 + 5 * t, t);
            Assert.AreEqual(sparse.ElapsedSeconds, dense.ElapsedSeconds, 1e-10);
            for (int i = 0; i <= 40; i++)
            {
                var a = sparse.BestGhost.Sample(i / 20.0);
                var b = dense.BestGhost.Sample(i / 20.0);
                Assert.AreEqual(a.X, b.X, 1e-10);
                Assert.AreEqual(0, Math.IEEERemainder(a.Yaw - b.Yaw, 360), 1e-10);
            }
        }
    }
}
