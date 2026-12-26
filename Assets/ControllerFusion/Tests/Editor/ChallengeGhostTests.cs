using System;
using NUnit.Framework;

namespace ControllerFusion.Samples
{
    public class ChallengeGhostTests
    {
        private static ChallengeRecord Result(double t, string id = "路", int revision = 1) =>
            new ChallengeRecord(id, revision, 0, new[] { t });

        [Test]
        public void ShortArcTailAndSnapshotIsolation()
        {
            var r = new ChallengeGhostRecorder("路", 1);
            Assert.True(r.TrySample(0, 0, 0, 0, 359));
            Assert.True(r.TrySample(.07, 7, 0, 0, 1));
            Assert.False(r.TryComplete(Result(.07, "a"), out _));
            Assert.False(r.TryComplete(Result(.07, "路", 2), out _));
            Assert.False(r.TryComplete(Result(.071), out _));
            Assert.True(r.TryComplete(Result(.07), out var g));
            Assert.AreEqual(3, g.FrameCount);
            r.Reset();
            Assert.False(r.TrySample(.01, 0, 0, 0, 0));
            Assert.True(r.TrySample(0, 100, 0, 0, 1));
            Assert.True(r.TrySample(.05, 200, 0, 0, 359));
            Assert.True(r.TryComplete(Result(.05), out var next));
            Assert.AreEqual(150, next.Sample(.025).X);
            Assert.Zero(next.Sample(.025).Yaw);
            Assert.AreEqual(7, g.Sample(1).X);
            Assert.AreEqual(6, g.Sample(.06).X, 1e-12);
            Assert.AreEqual(1, Math.Cos(g.Sample(.035).Yaw * Math.PI / 180), 1e-12);
            Assert.Zero(g.Sample(-1).X);
            Assert.Throws<ArgumentOutOfRangeException>(() => g.Sample(double.NaN));
        }

        [Test]
        public void InvalidInputsDoNotAdvanceAndLimitIsInclusive()
        {
            var r = new ChallengeGhostRecorder("路", 1);
            Assert.False(r.TrySample(-1, 0, 0, 0, 0));
            Assert.True(r.TrySample(0, 0, 0, 0, 0));
            Assert.True(r.TrySample(.05, 1, 0, 0, 0));
            foreach (double t in new[] { .05, .04, 600.001, double.NaN, double.PositiveInfinity })
                Assert.False(r.TrySample(t, 99, 0, 0, 0));
            Assert.False(r.TrySample(1, double.MaxValue, 0, 0, 0));
            Assert.False(r.TrySample(1, 0, double.NaN, 0, 0));
            Assert.False(r.TrySample(1, 0, 0, double.PositiveInfinity, 0));
            Assert.False(r.TrySample(1, 0, 0, 0, double.NaN));
            Assert.True(r.TrySample(600, 12000, 0, 0, 0));
            Assert.True(r.TryComplete(Result(600), out var g));
            Assert.AreEqual(12001, g.FrameCount);
            Assert.AreEqual(2, g.Sample(.1).X, 1e-10);
            Assert.True(ChallengeGhostCodec.TryDecode(ChallengeGhostCodec.Encode(g), Result(600), out _));
        }

        [Test]
        public void RandomPathAgainstIndependentReference()
        {
            var random = new Random(427);
            var r = new ChallengeGhostRecorder("路", 1);
            var times = new double[300];
            var values = new double[times.Length];
            for (int i = 0; i < times.Length; i++)
            {
                if (i > 0) times[i] = times[i - 1] + .002 + random.NextDouble() * .15;
                double v = values[i] = random.NextDouble() * 360;
                Assert.True(r.TrySample(times[i], v, -v, v * 3, v));
            }
            double end = times[times.Length - 1];
            Assert.True(r.TryComplete(Result(end), out var g));
            for (int i = g.FrameCount - 1; i >= 0; i--)
            {
                double t = Math.Min(i / 20.0, end);
                int j = Array.FindIndex(times, 1, s => s >= t);
                double f = (t - times[j - 1]) / (times[j] - times[j - 1]);
                double a = values[j - 1], b = values[j];
                double v = a * (1 - f) + b * f;
                var p = g.Sample(t);
                Assert.AreEqual(v, p.X, 1e-9);
                Assert.AreEqual(-v, p.Y, 1e-9);
                Assert.AreEqual(3 * v, p.Z, 1e-9);
                double yaw = a + Math.IEEERemainder(b - a, 360) * f;
                Assert.AreEqual(0, Math.IEEERemainder(yaw - p.Yaw, 360), 1e-9);
            }
        }

        [Test]
        public void CodecRejectsCorruptionAndDifferentResults()
        {
            var r = new ChallengeGhostRecorder("路", 1);
            r.TrySample(0, .123456789, 0, 0, 0);
            r.TrySample(.03, 1, 2, 3, 180.000001);
            var record = Result(.03);
            Assert.True(r.TryComplete(record, out var g));
            var bytes = ChallengeGhostCodec.Encode(g);
            Assert.True(ChallengeGhostCodec.TryDecode(bytes, record, out var old));
            Assert.AreEqual(g.Sample(.015).Yaw, old.Sample(.015).Yaw);
            Assert.AreEqual(.123456789, old.Sample(0).X, 1e-8);
            foreach (var other in new[] { Result(.031), Result(.03, "车"), Result(.03, "路", 2) })
                Assert.False(ChallengeGhostCodec.TryDecode(bytes, other, out _));
            for (int i = 0; i < bytes.Length; i++)
            {
                Assert.False(ChallengeGhostCodec.TryDecode(bytes.AsSpan(0, i).ToArray(), record, out _));
                bytes[i] ^= 255;
                Assert.False(ChallengeGhostCodec.TryDecode(bytes, record, out _));
                bytes[i] ^= 255;
            }
            Array.Resize(ref bytes, bytes.Length + 1);
            Assert.False(ChallengeGhostCodec.TryDecode(bytes, record, out _));
            Assert.False(ChallengeGhostCodec.TryDecode(new byte[300000], record, out _));
            Assert.AreEqual(3, old.Sample(.03).Z);
        }

        [Test]
        public void InterpolatedGatesAndSlowerRestartKeepBest()
        {
            var session = new ChallengeSession("路", 1, 0);
            var course = new ChallengeCourse(new[] {
                new ChallengeGate(0, 0, 0, 1, 0, 1, 1),
                new ChallengeGate(2, 0, 0, 1, 0, 1, 1) }, session);
            var r = new ChallengeGhostRecorder("路", 1);
            ChallengeGhost best = null;
            foreach (int step in new[] { 1, 2 })
            {
                course.Reset();
                r.Reset();
                course.Sample(-1, 0, 0, 0);
                Assert.AreEqual(1, course.Sample(1, 0, 0, 2 * step));
                Assert.True(r.TrySample(0, 0, 0, 0, 0));
                Assert.True(r.TrySample(session.GetElapsedSeconds(2 * step), 1, 0, 0, 0));
                Assert.AreEqual(1, course.Sample(3, 0, 0, 4 * step));
                Assert.AreEqual(ChallengeRunPhase.Finished, session.Phase);
                Assert.True(r.TrySample(session.LastResult.TotalSeconds, 2, 0, 0, 0));
                if (session.IsPersonalBest && r.TryComplete(session.LastResult, out var candidate))
                    best = candidate;
                Assert.AreEqual(2, best.TotalSeconds);
                Assert.AreEqual(1, best.Sample(1).X);
            }
        }
    }
}
