using System.Linq;
using ControllerFusion.Samples;
using NUnit.Framework;
using UnityEngine;

namespace ControllerFusion.Tests
{
    public class PresentationBoundaryTests
    {
        [Test]
        public void PlaybackAndEffectsDoNotDependOnCameraOrBootstrap()
        {
            var playback = typeof(WallClipPreview).Assembly;
            Assert.AreEqual("ControllerFusion.Animation", playback.GetName().Name);
            var animationRefs = playback.GetReferencedAssemblies().Select(a => a.Name).ToArray();
            CollectionAssert.Contains(animationRefs, "Kybernetik.Animancer");
            CollectionAssert.DoesNotContain(animationRefs, "ControllerFusion.Effects");
            foreach (var assembly in new[] { playback, typeof(SkylineEffects).Assembly })
            {
                var refs = assembly.GetReferencedAssemblies().Select(a => a.Name).ToArray();
                foreach (var name in new[] { "Unity.InputSystem", "Cinemachine", "ControllerFusion.Camera",
                    "ControllerFusion.Course", "ControllerFusion.Bootstrap", "Assembly-CSharp" })
                    CollectionAssert.DoesNotContain(refs, name, assembly.GetName().Name);
            }
            Assert.AreEqual("ControllerFusion.Bootstrap", typeof(ParkourSession).Assembly.GetName().Name);
            Assert.AreEqual("ControllerFusion.Camera", typeof(WallRunFeedback).Assembly.GetName().Name);
        }

        [Test]
        public void LateShutdownCannotEraseTheNewPublishersState()
        {
            var track = new CircuitFeedback { DynamicLens = false };
            var first = new object();
            var next = new object();
            track.Bind(first);
            track.Bind(next);
            track.Active = true;
            track.Speed = 12;
            track.Stop(first);
            Assert.IsFalse(track.Owns(first));
            Assert.IsTrue(track.Active);
            Assert.AreEqual(12, track.Speed);
            track.Stop(next);
            Assert.IsFalse(track.Active);
            Assert.AreEqual(0, track.Speed);
            Assert.IsFalse(track.DynamicLens);
        }

        [Test]
        public void MotionSetAndSlideLensSurviveAssemblySplit()
        {
            var set = Resources.Load<MotionSet>("MotionSet");
            Assert.IsTrue(set && set.flow && set.jump && set.landing && set.slide);
            Assert.AreSame(Resources.Load<SlideLens>("SlideLens"), set.slide);
            Assert.IsTrue(Resources.Load<ParkourLibrary>("ParkourBaked"));
        }
    }
}
