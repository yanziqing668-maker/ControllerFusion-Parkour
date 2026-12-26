using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace ControllerFusion.Samples
{
    public class ChallengeSessionTests
    {
        [Test]
        public void ValidateCourseAndSnapshot()
        {
            var source = new[] { 2d, 5d };
            var best = new ChallengeRecord("A", 1, 0, source);
            source[0] = 9;
            Assert.AreEqual(2, best.CumulativeSeconds[0]);
            Assert.Throws<NotSupportedException>(() => ((IList<double>)best.CumulativeSeconds)[0] = 9);
            Assert.Throws<ArgumentException>(() => new ChallengeSession(" ", 1, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ChallengeSession("A", -1, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ChallengeSession("A", 1, -1));
            Assert.Throws<ArgumentException>(() => new ChallengeSession("B", 1, 1, best));
            Assert.Throws<ArgumentException>(() => new ChallengeSession("A", 2, 1, best));
            Assert.Throws<ArgumentException>(() => new ChallengeSession("A", 1, 0, best));
        }

        [Test]
        public void SameFrameFinishAndTie()
        {
            var s = new ChallengeSession("A", 0, 0);
            Assert.IsTrue(s.TryStart(9));
            Assert.IsTrue(s.TryFinish(9));
            var first = s.Best;
            Assert.IsTrue(s.IsPersonalBest);
            Assert.IsTrue(s.TryGetLatestSplit(out var split));
            Assert.IsNull(split.DeltaSeconds);
            Assert.IsFalse(s.TryFinish(10));
            Assert.IsTrue(s.TryRestart(9));
            Assert.IsFalse(s.TryGetLatestSplit(out _));
            Assert.IsNull(s.LastResult);
            Assert.IsTrue(s.TryStart(0));
            Assert.IsTrue(s.TryFinish(0));
            Assert.IsFalse(s.IsPersonalBest);
            Assert.AreSame(first, s.Best);
            Assert.AreNotSame(first, s.LastResult);
            Assert.IsTrue(s.TryGetSplit(1, out split));
            Assert.AreEqual(0, split.DeltaSeconds);
        }

        [Test]
        public void RetryAndWholeRunComparison()
        {
            var s = new ChallengeSession("A", 1, 3);
            s.TryStart(10);
            s.TryPassCheckpoint(1, 14);
            Assert.IsTrue(s.TryRetry(16));
            Assert.AreEqual(6, s.GetElapsedSeconds(16));
            Assert.IsFalse(s.TryPassCheckpoint(2, 15));
            Assert.IsFalse(s.TryGetSplit(2, out _));
            s.TryPassCheckpoint(2, 21);
            s.TryPassCheckpoint(3, 25);
            s.TryFinish(30);
            var first = s.Best;
            Assert.AreEqual(1, first.RetryCount);
            Assert.IsTrue(s.TryGetSplit(2, out var split));
            Assert.AreEqual(7, split.SegmentSeconds);
            s.TryRestart(30);
            s.TryStart(0);
            s.TryPassCheckpoint(1, 5);
            s.TryPassCheckpoint(2, 9);
            s.TryPassCheckpoint(3, 15);
            s.TryFinish(18);
            Assert.IsTrue(s.IsPersonalBest);
            CollectionAssert.AreEqual(new[] { 4, 11, 15, 20 }, first.CumulativeSeconds);
            CollectionAssert.AreEqual(new[] { 5, 9, 15, 18 }, s.Best.CumulativeSeconds);
            for (int i = 1; i <= 4; i++)
            {
                Assert.IsTrue(s.TryGetSplit(i, out split));
                Assert.AreEqual(new[] { 1, -2, 0, -2 }[i - 1], split.DeltaSeconds);
            }
        }

        [Test]
        public void RandomEventsFollowModel()
        {
            var rng = new Random(2602);
            var s = new ChallengeSession("A", 0, 2);
            var points = new List<double>();
            double[] best = null, baseline = null;
            int start = 0, last = 0, retries = 0;
            bool active = false, pb = false;
            for (int i = 0; i < 20000; i++)
            {
                int action = rng.Next(8);
                int now = last + rng.Next(-1, 5);
                int point = action == 2 ? rng.Next(4) : points.Count + 1;
                bool valid = active && points.Count < 3 && now >= last;
                bool actual;
                switch (action)
                {
                    case 0:
                        valid = !active;
                        actual = s.TryStart(now);
                        if (valid)
                        {
                            active = true;
                            start = now;
                            baseline = best;
                        }
                        break;
                    case 1:
                        valid = active && now >= last;
                        actual = s.TryRestart(now);
                        if (valid)
                        {
                            active = pb = false;
                            retries = start = now = 0;
                            points.Clear();
                        }
                        break;
                    case 2:
                    case 3:
                    case 4:
                        valid &= points.Count < 2 && point == points.Count + 1;
                        actual = s.TryPassCheckpoint(point, now);
                        if (valid) points.Add(now - start);
                        break;
                    case 5:
                        actual = s.TryRetry(now);
                        if (valid) retries++;
                        break;
                    default:
                        valid &= points.Count == 2;
                        actual = s.TryFinish(now);
                        if (valid)
                        {
                            points.Add(now - start);
                            pb = best == null || points[2] < best[2];
                            if (pb) best = points.ToArray();
                        }
                        break;
                }

                if (valid) last = now;
                Assert.AreEqual(valid, actual, "Event {0}", i);
                Assert.AreEqual(!active ? ChallengeRunPhase.Ready : points.Count == 3 ?
                    ChallengeRunPhase.Finished : ChallengeRunPhase.Running, s.Phase);
                Assert.AreEqual(Math.Min(2, points.Count), s.LastCheckpoint);
                Assert.AreEqual(retries, s.RetryCount);
                Assert.AreEqual(last - start, s.GetElapsedSeconds(last));
                Assert.AreEqual(pb, s.IsPersonalBest);
                Assert.AreEqual(points.Count, s.SplitCount);
                Assert.AreEqual(points.Count == 3 ? points : null, s.LastResult?.CumulativeSeconds);
                Assert.AreEqual(best, s.Best?.CumulativeSeconds);
                Assert.IsFalse(s.TryGetSplit(points.Count + 1, out _));
                for (int j = 0; j < points.Count; j++)
                {
                    Assert.IsTrue(s.TryGetSplit(j + 1, out var split));
                    Assert.AreEqual(points[j], split.CumulativeSeconds);
                    Assert.AreEqual(points[j] - (j == 0 ? 0 : points[j - 1]), split.SegmentSeconds);
                    Assert.AreEqual(points[j] - baseline?[j], split.DeltaSeconds);
                }
            }
        }
    }
}
