using ControllerFusion.Samples;
using NUnit.Framework;

public class ChallengeRaceTests
{
    static ChallengeGate Gate(int x) => new ChallengeGate(x, 0, 0, 1, 0, 2, 2);
    protected static readonly ChallengeGate[] Gates = { Gate(0), Gate(1), Gate(2) };

    [Test]
    public void PauseAndReplay()
    {
        var race = new ChallengeRace("a", 1, Gates);
        race.Sample(0,-1,0,0,0);
        race.Sample(1.5,.5,0,0,0);
        Assert.True(race.Pause());
        Assert.True(race.Resume(11.5,.5,0,0,0));
        Assert.AreEqual(2, race.Sample(14,3,0,0,0));
        Assert.AreEqual(2, race.Seconds);
        var replay = race.CreateReplay();
        replay.Play();
        replay.Advance(.5,2);
        replay.Pause();
        replay.Advance(1);
        Assert.AreEqual(1, replay.Seconds);
        replay.Seek(20);
        replay.Play();
        Assert.AreEqual(0, replay.Seconds);
        Assert.AreEqual(2, race.Seconds);
    }

    [Test, SetCulture("fr-FR")]
    public void FeedbackAndText()
    {
        var race = new ChallengeRace("a", 1, Gates);
        string events = "";
        race.GatePassed += i => events += i;
        race.Finished += () => events += "F";
        race.NewBest += () => events += "B";
        race.SaveNeeded += () => events += "S";
        race.Sample(0,-1,0,0,0);
        race.Sample(4,3,0,0,0);
        race.Sample(5,4,0,0,0);
        Assert.AreEqual("012FBS", events);
        Assert.AreEqual(1, race.Hud.Split.Value.SegmentSeconds);
        var label = new ChallengeTimeText(true);
        Assert.AreEqual("--", label.Show(null));
        Assert.AreEqual("+01:00:00.000", label.Show(3599.9996));
        Assert.AreSame(label.Show(3600), label.Show(3600.0001));
        Assert.AreEqual("00:00:00.000", label.Show(-.0001));
        Assert.AreEqual("-00:00:00.001", label.Show(-.001));
    }
}
