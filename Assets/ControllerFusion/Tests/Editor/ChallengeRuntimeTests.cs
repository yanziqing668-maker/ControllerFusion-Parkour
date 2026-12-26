using System;
using ControllerFusion.Samples;
using NUnit.Framework;

public class ChallengeRuntimeTests
{
    static ChallengeGate Gate(double x) => new ChallengeGate(x,0,0,1,0,1,1);
    static readonly ChallengeGate[] Gates = { Gate(0), Gate(1), Gate(2) };

    [TestCase(30)]
    [TestCase(60)]
    [TestCase(90)]
    [TestCase(144)]
    [TestCase(1)]
    public void LinearMotion(int hz)
    {
        var race = new ChallengeRace("route",1,Gates);
        for (int i = 0; i <= 2 * hz; i++)
        {
            double t = i / (double)hz;
            race.Sample(t,4*t-1,0,0,90);
        }
        Assert.AreEqual(.5,race.Result.TotalSeconds,1e-10);
        Assert.AreEqual(1,race.BestGhost.Sample(.25).X,1e-5);
        Assert.AreEqual(90,race.BestGhost.Sample(.25).Yaw);
    }

    [Test]
    public void RandomClock()
    {
        var random = new Random(60219);
        var race = new ChallengeRace("route",1,Gates);
        double now = 0, expected = 0;
        bool paused = false;
        race.Sample(0,-.5,0,0,0);
        race.Sample(++now,.5,0,0,0);
        expected = .5;
        for (int i = 0; i < 5000; i++)
        {
            double dt = random.Next(1,100)/1000.0;
            now += dt;
            switch (random.Next(12))
            {
                case 0:
                    race.Restart(now,-.5,0,0,0);
                    race.Sample(++now,.5,0,0,0);
                    expected = .5;
                    paused = false;
                    break;
                case 1 when paused:
                    Assert.True(race.Resume(now,.5,0,0,0));
                    paused = false;
                    break;
                default:
                    race.Sample(now,.5,0,0,0);
                    if (!paused) expected += dt;
                    if (!paused && random.Next(4) == 0) paused = race.Pause();
                    break;
            }
            Assert.AreEqual(expected,race.Seconds,1e-8);
            Assert.AreEqual(paused,race.Hud.Paused);
        }
        if (!paused) race.Pause();
        Assert.True(race.Resume(++now,3,0,0,0));
        Assert.AreEqual(ChallengeRunPhase.Ready,race.Phase);
        Assert.AreEqual(0,race.Sample(++now,4,0,0,0));
    }

    [TestCase(600)]
    [TestCase(601)]
    public void RecordingBoundary(int duration)
    {
        var old = new ChallengeRecord("route",1,0,new double[] {400,700});
        var race = new ChallengeRace("route",1,Gates,old);
        race.Sample(0,-1,0,0,0);
        race.Sample(duration*2,3,0,0,0);
        Assert.AreEqual(duration,race.Best.TotalSeconds);
        Assert.AreEqual(duration == 600,race.CreateReplay() != null);
        Assert.AreEqual(duration == 600,race.BestGhost != null);
    }

#if NET8_0_OR_GREATER
    [Test]
    public void StableSampling()
    {
        var race = new ChallengeRace("route",1,Gates);
        race.Sample(0,-1,0,0,0);
        race.Sample(1200,3,0,0,0);
        race.Restart(1201,-1,0,0,0);
        int i = 1;
        for (; i <= 10000; i++) race.Sample(1201+i*.001,.5,0,0,0);
        var timer = new System.Diagnostics.Stopwatch();
        long before = GC.GetAllocatedBytesForCurrentThread();
        timer.Start();
        for (; i <= 210000; i++)
        {
            race.Sample(1201+i*.001,.5,0,0,0);
            _ = race.Hud;
        }
        timer.Stop();
        long bytes = GC.GetAllocatedBytesForCurrentThread()-before;
        TestContext.WriteLine($"200000 Sample + Hud: {timer.Elapsed.TotalMilliseconds:F3} ms, {bytes} bytes");
        Assert.AreEqual(0,bytes);
        Assert.AreEqual(ChallengeRunPhase.Running,race.Phase);
    }
#endif
}
