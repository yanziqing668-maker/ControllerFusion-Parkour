using System;
using ControllerFusion.Samples;
using NUnit.Framework;

public class SprintTrialTests
{
    private static readonly SprintTrialRoute H = SprintTrialRoute.H;

    private static void Run(SprintTrial trial, int hz, int missing = 0, double speed = 8, bool yaw = true)
    {
        trial.Restart();
        for (int i = 0; i <= Math.Ceiling(73 * hz / speed); i++)
        {
            double t = i / (double)hz, z = speed * t;
            double y = 6 + 2.78 * Math.Clamp((z - 29) / 1.8, 0, 1)
                - 8.78 * Math.Clamp((z - 44) / 12, 0, 1);
            var action = z >= 9 && z < 12 ? SprintAction.Vault :
                z >= 20 && z < 25.7 ? SprintAction.Slide :
                z >= 29 && z < 30.5 ? SprintAction.Rise :
                z >= 57 && z < 65 ? SprintAction.Roll : SprintAction.Move;
            if ((int)action == missing + 1 && missing != 0) action = SprintAction.Unknown;
            trial.Sample(new SprintFrame(t, 0, y, z, action, yaw ? (z < 1.2 ? 359 : 1) : (double?)null));
        }
    }

    [Test]
    public void SeededModel()
    {
        var random = new Random(15017);
        var trial = new SprintTrial(H);
        double best = double.PositiveInfinity;
        for (int i = 0; i < 120; i++)
        {
            int hz = new[]{30,60,90,120}[random.Next(4)];
            int missing = i % 5;
            double speed = 5 + 5 * random.NextDouble();
            var prior = trial.Best;
            Run(trial, hz, missing, speed);
            if (missing == 0)
            {
                Assert.AreEqual(SprintStatus.Finished, trial.Hud.Status, trial.Hud.Reason);
                Assert.AreEqual(71 / speed, trial.Completed.TotalSeconds, 1e-9);
                best = Math.Min(best, 71 / speed);
            }
            else
            {
                Assert.AreEqual("Missing " + H.Zones[missing-1].Action, trial.Hud.Reason);
                Assert.AreSame(prior, trial.Best);
            }
            Assert.AreEqual(best, trial.Best.Record.TotalSeconds, 1e-9);
        }
    }

    [Test]
    public void AtomicBestAndReplay()
    {
        var t = new SprintTrial(H);
        Run(t,60);
        Assert.AreEqual(SprintResult.First,t.Result);
        var first = t.Best;
        Run(t,60);
        Assert.AreEqual(SprintResult.Tied,t.Result);
        Assert.AreEqual(0,t.SegmentDelta.Value,1e-10);
        Run(t,30,0,7);
        Assert.AreEqual(SprintResult.Slower,t.Result);
        Assert.AreSame(first,t.Best);
        var replay = new SprintTrialReplay(first,1);
        replay.Play(); replay.Advance(.025);
        Assert.AreEqual(1.2,replay.Pose.Z,1e-8);
        Assert.Less(Math.Abs(Math.IEEERemainder(replay.Yaw.Value,360)),1.1);
        replay.Pause(); replay.Advance(2);
        Assert.AreEqual(.025,replay.Seconds);
        replay.Play(); replay.Advance(100);
        Assert.IsFalse(replay.Playing);
        Assert.AreEqual(first.Record.CumulativeSeconds[0],replay.Seconds);
        replay.Restart();
        Assert.AreEqual(0,replay.Seconds);
        Run(t,120,0,10,false);
        Assert.AreEqual(SprintResult.Improved,t.Result);
        Assert.IsNull(new SprintTrialReplay(t.Best).Yaw);
    }

    [Test]
    public void SaveBoundaries()
    {
        var t = new SprintTrial(H);
        Run(t,60);
        byte[] bytes = SprintTrialCodec.Encode(t.Best);
        Assert.IsTrue(SprintTrialCodec.TryDecode(bytes,H,out var best));
        Assert.AreEqual(4,best.Events.Count);
        var other = new SprintTrialRoute("H",H.Revision + 1,5,1,6,72,0,H.Zones[0],H.Zones[1],H.Zones[2],H.Zones[3]);
        Assert.IsFalse(SprintTrialCodec.TryDecode(bytes,other,out _));
        Assert.Throws<ArgumentException>(()=>new SprintTrial(other,best));
        Assert.IsFalse(SprintTrialCodec.TryDecode(new byte[900000],H,out _));
        Assert.IsFalse(SprintTrialCodec.TryDecode(bytes.AsSpan(0,bytes.Length-1).ToArray(),H,out _));
        bytes[60] ^= 1;
        Assert.IsFalse(SprintTrialCodec.TryDecode(bytes,H,out _));
        foreach (var time in new[]{double.NaN,7d})
        {
            bytes = SprintTrialCodec.Encode(best);
            System.Buffers.Binary.BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(6),BitConverter.DoubleToInt64Bits(time));
            using var sha = System.Security.Cryptography.SHA256.Create();
            sha.ComputeHash(bytes,0,bytes.Length-32).CopyTo(bytes,bytes.Length-32);
            Assert.IsFalse(SprintTrialCodec.TryDecode(bytes,H,out _));
        }
    }

    [TestCase(0,0,0,"Invalid time")]
    [TestCase(.2,0,0,"Sampling gap")]
    [TestCase(.01,0,72,"Teleport")]
    [TestCase(.02,5.001,0,"Outside corridor")]
    [TestCase(.02,0,-.3,"Reverse")]
    [TestCase(.02,double.NaN,0,"Nonfinite frame")]
    public void Invalid(double time,double x,double z,string reason)
    {
        var t = new SprintTrial(H);
        t.Sample(new SprintFrame(0,0,6,0,SprintAction.Move));
        t.Sample(new SprintFrame(time,x,6,z,SprintAction.Move));
        Assert.AreEqual(reason,t.Hud.Reason);
        Assert.IsNull(t.Best);
    }

    [TestCase(126, SprintAction.Air, "Unsafe exit Vault")]
    [TestCase(230, SprintAction.Move, "Slide interrupted")]
    [TestCase(254, SprintAction.Unknown, "Unsafe exit Slide")]
    public void RequireExitEvidence(int altered, SprintAction replacement, string reason)
    {
        var t = new SprintTrial(H);
        for (int i=0; i<=254; i++)
        {
            var action = i >= 200 ? SprintAction.Slide :
                i >= 90 && i < 120 ? SprintAction.Vault : SprintAction.Move;
            t.Sample(new SprintFrame(i/60d,0,6,i/10d,i == altered ? replacement : action));
        }
        Assert.AreEqual(reason,t.Hud.Reason);
        Assert.IsNull(t.Best);
    }

    [Test]
    public void PauseAndExit()
    {
        var t = new SprintTrial(H);
        void Step(double time,double z) => t.Sample(new SprintFrame(time,5,6,z,SprintAction.Move));
        Step(0,0); Step(.05,1); t.Pause(); Step(4,10); t.Resume(); Step(5,1); Step(5.05,2);
        Assert.AreEqual(.05,t.Hud.Seconds,1e-9);
        t.Pause(); t.Resume(); Step(6,3);
        Assert.AreEqual("Moved while paused",t.Hud.Reason);
        t.Restart(); Step(7,1);
        Assert.AreEqual("Missing approach",t.Hud.Reason);
        t.Exit(); Step(8,0);
        Assert.AreEqual(SprintStatus.Exited,t.Hud.Status);
    }

#if NET8_0_OR_GREATER
    [Test]
    public void HotPath()
    {
        var t = new SprintTrial(H);
        for (int i=0;i<5000;i++) t.Sample(new SprintFrame(i/240d,0,6,Math.Min(i/240d,2),SprintAction.Move));
        var timer = System.Diagnostics.Stopwatch.StartNew();
        long initial = GC.GetAllocatedBytesForCurrentThread();
        double sum = 0;
        for (int i=5000;i<105000;i++)
        {
            t.Sample(new SprintFrame(i/240d,0,6,2,SprintAction.Move));
            sum += t.Hud.Seconds;
        }
        long bytes = GC.GetAllocatedBytesForCurrentThread()-initial;
        timer.Stop();
        TestContext.Progress.WriteLine($"B15 frames=100000 ms={timer.Elapsed.TotalMilliseconds:F3} allocated={bytes} checksum={sum}");
        Assert.AreEqual(SprintStatus.Running,t.Hud.Status);
        Assert.AreEqual(0,bytes);
    }
#endif
}
