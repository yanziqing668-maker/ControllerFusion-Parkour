using ControllerFusion.Samples;
using NUnit.Framework;
using UnityEngine;

namespace ControllerFusion.Tests
{
    public sealed class MotionArtTests
    {
        [Test]
        public void SharedSheetLoadsTheAuthoredTracks()
        {
            var art = Resources.Load<MotionArt>(MotionArt.Key);
            Assert.IsTrue(art);
            Assert.IsTrue(art.transfer.Configured && art.flight.Configured);
            Assert.Greater(art.sprint.drive.length, 1);
            Assert.Greater(art.wall.stepHeight.length, 1);
            Assert.Greater(art.wall.stepHeight.Evaluate(0), art.wall.stepHeight.Evaluate(1));
            if (art.wallLoop) Assert.IsTrue(art.wallLoop.humanMotion && art.wallLoop.isLooping);
        }

        [Test]
        public void ExplicitSlotOrEventEditsTakePrecedence()
        {
            var art = ScriptableObject.CreateInstance<MotionArt>();
            var slot = ScriptableObject.CreateInstance<MotionSlot>();
            try
            {
                var wall = Resources.Load<MotionSet>("MotionSet").Find("Animator/Wall Run");
                slot.clip = slot.baseline = wall.baseline;
                Assert.IsFalse(art.CanUseLoop(slot));
                art.wallLoop = wall.baseline;
                Assert.IsTrue(art.CanUseLoop(slot));
                slot.eventDelay = .1f;
                Assert.IsFalse(art.CanUseLoop(slot));
                slot.eventDelay = 0;
                slot.clip = wall.original;
                Assert.IsFalse(art.CanUseLoop(slot));
            }
            finally { Object.DestroyImmediate(slot); Object.DestroyImmediate(art); }
        }

        [Test]
        public void TransferStaysContinuousBetweenAuthoredPoses()
        {
            Assert.IsFalse(new TransferStyle().Configured);
            var track = Resources.Load<MotionArt>(MotionArt.Key).transfer;
            Assert.AreEqual(track.push.center, track.Sample(-1).center);
            Assert.Less(Vector3.Distance(track.Sample(5).leadFoot, track.step.leadFoot), .0001f);
            var last = track.Sample(0);
            for (int i = 1; i <= 60; ++i)
            {
                var p = track.Sample(track.timing.Evaluate(i / 60f));
                Assert.Greater(p.center.y, 0);
                Assert.Less(Vector3.Distance(last.center, p.center), .1f);
                Assert.Less(Vector3.Distance(last.leadHand, p.leadHand), .25f);
                Assert.Less(Vector3.Distance(last.pushFoot, p.pushFoot), .25f);
                last = p;
            }
        }
    }
}
