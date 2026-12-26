using System;
using System.IO;
using ControllerFusion.Samples;
using NUnit.Framework;

public class ChallengeSaveTests
{
    const string Id = "../路线/\\a";
    readonly ChallengeGate[] gates = {
        new ChallengeGate(0,0,0,1,0,1,1), new ChallengeGate(2,0,0,1,0,1,1)
    };

    sealed class Interrupted : IChallengeFiles
    {
        public Exception Failure;
        public byte[] Data;
        public byte[] Read(string path) => Data;
        public void Commit(string path, byte[] data, bool backup)
        {
            if (Failure != null)
            {
                var temporary = new byte[data.Length / 2];
                Array.Copy(data, temporary, temporary.Length);
                throw Failure;
            }
            Data = data;
        }
    }

    [Test]
    public void RetryAndCorruption()
    {
        var race = new ChallengeRace(Id, 1, gates);
        race.Sample(0,-1,0,0,0);
        race.Sample(4,3,0,0,0);
        var files = new Interrupted();
        var store = new ChallengeStore(Path.GetTempPath(), files);
        foreach (var error in new Exception[] { new UnauthorizedAccessException(), new IOException("full") })
        {
            files.Failure = error;
            Assert.False(race.Save(store));
            Assert.True(race.Dirty);
            Assert.AreEqual(2, race.Best.TotalSeconds);
        }
        files.Failure = null;
        Assert.True(race.Save(store));
        Assert.False(race.Dirty);
        files.Data[files.Data.Length - 33] ^= 1;
        Assert.True(store.Load(Id,1,0,out var best,out var missing));
        Assert.IsNull(missing);
        Assert.AreEqual(2,best.TotalSeconds);
        files.Data = ChallengeSave.Encode(best);
        Assert.True(store.Load(Id,1,0,out _,out missing));
        Assert.IsNull(missing);
        files.Data[3] = 0;
        Assert.False(store.Load(Id,1,0,out _,out _));
        files.Data = new byte[ChallengeSave.Limit + 1];
        Assert.False(store.Load(Id,1,0,out _,out _));
    }

    [Test]
    public void ReplaceAndFallback()
    {
        string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString())).FullName;
        try
        {
            var store = new ChallengeStore(root);
            var race = new ChallengeRace(Id,1,gates);
            race.Sample(0,-1,0,0,0);
            race.Sample(4,3,0,0,0);
            Assert.True(race.Save(store));
            Assert.False(store.Load(Id,2,0,out _,out _));
            Assert.False(store.Load("other",1,0,out _,out _));
            Assert.True(store.Load(Id,1,0,out var best,out var ghost));
            Assert.NotNull(ghost);
            race = new ChallengeRace(Id,1,gates,best,ghost);
            Assert.AreEqual(OpponentState.Waiting,race.Opponent(out _));
            race.Sample(0,-1,0,0,0);
            race.Sample(8,3,0,0,0);
            Assert.AreEqual(OpponentState.Expired,race.Opponent(out _));
            Assert.AreEqual(4,race.CreateReplay().Duration);
            Assert.False(race.Dirty);
            race.Restart(9,-1,0,0,0);
            race.Sample(11,3,0,0,0);
            Assert.AreEqual(OpponentState.Visible,race.Opponent(out var pose));
            Assert.AreEqual(1,pose.X,1e-5);
            Assert.AreEqual(-1,race.Hud.Split.Value.DeltaSeconds);
            Assert.True(race.Save(store));
            Assert.True(store.Load(Id,1,0,out best,out _));
            Assert.AreEqual(1,best.TotalSeconds);
            File.WriteAllBytes(Directory.GetFiles(root,"*.b06")[0], new byte[2]);
            Assert.True(store.Load(Id,1,0,out best,out ghost));
            Assert.AreEqual(2,best.TotalSeconds);
            Assert.NotNull(ghost);
            Assert.IsEmpty(Directory.GetFiles(root,"*.tmp"));
        }
        finally { Directory.Delete(root,true); }
    }

    [Test]
    public void MissingNewRecordingNeverUsesPreviousTrack()
    {
        var files = new Interrupted();
        var store = new ChallengeStore(Path.GetTempPath(),files);
        var race = new ChallengeRace(Id,1,gates);
        race.Sample(0,-1,0,0,0);
        race.Sample(8,3,0,0,0);
        Assert.True(race.Save(store));
        race.Restart(9,-1,0,0,0);
        race.Sample(10,0,0,0,0);
        race.Sample(11,1,1e40,0,0);
        race.Sample(12,1,0,0,0);
        race.Sample(13,2,0,0,0);
        Assert.AreEqual(3,race.Best.TotalSeconds);
        Assert.IsNull(race.BestGhost);
        files.Failure = new IOException("interrupted");
        Assert.False(race.Save(store));
        Assert.True(store.Load(Id,1,0,out var record,out var track));
        Assert.AreEqual(4,record.TotalSeconds);
        Assert.NotNull(track);
        files.Failure = null;
        Assert.True(race.Save(store));
        Assert.True(store.Load(Id,1,0,out record,out track));
        Assert.AreEqual(3,record.TotalSeconds);
        Assert.IsNull(track);
    }
}
