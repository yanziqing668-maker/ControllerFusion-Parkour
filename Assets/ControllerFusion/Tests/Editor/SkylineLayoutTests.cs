using System.Linq;
using ControllerFusion.Samples;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ControllerFusion.Tests
{
    public class SkylineLayoutTests
    {
        [Test]
        public void CourseHasNoDependencyOnDemoOrCameraImplementations()
        {
            var course = typeof(PreviewCourse).Assembly;
            Assert.AreEqual("ControllerFusion.Course", course.GetName().Name);
            var dependencies = course.GetReferencedAssemblies().Select(a => a.Name).ToArray();
            CollectionAssert.Contains(dependencies, "ControllerFusion.Challenge");
            CollectionAssert.Contains(dependencies, "ControllerFusion.Runtime");
            CollectionAssert.DoesNotContain(dependencies, "Assembly-CSharp");
            CollectionAssert.DoesNotContain(dependencies, "Cinemachine");
            CollectionAssert.DoesNotContain(dependencies, "Unity.InputSystem");
            Assert.IsFalse(typeof(SkylineLayout).Assembly.GetReferencedAssemblies()
                .Any(a => a.Name.StartsWith("UnityEngine")));
        }

        [Test]
        public void MovingObstaclesMovesCuesWithoutChangingTheBuiltSnapshot()
        {
            var asset = AssetDatabase.LoadAssetAtPath<SkylineProfile>("Assets/ControllerFusion/Resources/SkylineProfile.asset");
            Assert.IsNotNull(asset);
            var copy = Object.Instantiate(asset);
            try
            {
                copy.beam = 87;
                copy.upperRail = 49;
                copy.zoneLength = 20;
                copy.turnRate = 135;
                var built = copy.Capture();
                var steering = copy.CaptureSteering();
                copy.beam = 90;
                copy.upperRail = 51;
                copy.zoneLength = 21;
                copy.turnRate = 150;
                var changed = copy.Capture();
                Assert.AreEqual("Jump to the roof", built.ApproachCue(88, false));
                Assert.AreEqual("C at cyan", changed.ApproachCue(88, false));
                Assert.AreEqual("Jump at gold / Hold W", built.RunwayCue(2, 15));
                Assert.AreEqual("Vault the rail", changed.RunwayCue(2, 15));
                Assert.AreNotEqual(built.WeaveCue(40), changed.WeaveCue(40));
                Assert.AreEqual(135, steering.TurnRate);
                Assert.AreEqual(150, copy.CaptureSteering().TurnRate);
            }
            finally { Object.DestroyImmediate(copy); }
        }

        [Test]
        public void InvalidInputsCannotInvertTheObstacleOrder()
        {
            var layout = new SkylineLayout(200, -1, float.NaN, 0, -5, 0, 0, 0, float.PositiveInfinity);
            Assert.Less(layout.Beam + 1, layout.Step - 4);
            Assert.Less(layout.Step, layout.Rail);
            Assert.Less(layout.Rail, layout.Edge - 2);
            Assert.Less(layout.Edge, layout.Landing);
            Assert.AreEqual(20, layout.ZoneLength);
            Assert.AreEqual(135, new SteeringSettings(float.NaN, 0, 0, 0).TurnRate);
        }
    }
}
