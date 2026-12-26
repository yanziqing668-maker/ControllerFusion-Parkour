using ControllerFusion.Samples;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ControllerFusion.Tests
{
    public class CircuitSessionTests
    {
        [Test]
        public void RetryAndExitKeepIndependentRecords()
        {
            var run = new CircuitSession();
            foreach (CircuitMode mode in System.Enum.GetValues(typeof(CircuitMode)))
            {
                run.Restart(mode, CircuitRules.Default, 1);
                Assert.IsNull(run.BestSeconds);
                Assert.IsTrue(run.TryStart(2, 4.2f, 4f));
                Assert.IsTrue(run.TryFinish(5));
                Assert.IsFalse(run.TryFinish(6));
                Assert.AreEqual(3f, run.Elapsed(8));
                run.Exit();
                Assert.AreEqual(SprintStatus.Exited, run.Status);
            }
            run.Restart(CircuitMode.Full, CircuitRules.Default, 9);
            Assert.IsTrue(run.TryStart(10, .2f));
            Assert.IsTrue(run.TryFinish(15));
            Assert.AreEqual(3d, run.BestSeconds);
        }

        [Test]
        public void FailedAttemptCannotScore()
        {
            var run = new CircuitSession();
            run.Restart(CircuitMode.Full, default, 0);
            Assert.IsFalse(run.TryStart(1, .19f));
            Assert.IsTrue(run.TryStart(2, .2f));
            Assert.IsTrue(run.TryFail());
            Assert.IsFalse(run.TryFinish(3));
            Assert.IsNull(run.BestSeconds);
            run.Restart(CircuitMode.Full, CircuitRules.Default, 4);
            Assert.IsTrue(run.TryStart(5, .2f));
            Assert.IsTrue(run.TryFinish(6));
            Assert.AreEqual(1d, run.BestSeconds);
        }

        [Test]
        public void DropAndFinishUseStrictBounds()
        {
            var rules = new CircuitRules(float.NaN, 3, 5, .3f, 2);
            Assert.AreEqual(.2f, rules.StartDistance);
            Assert.IsFalse(rules.HasFallen(-3, false, 10));
            Assert.IsTrue(rules.HasFallen(-3.1f, false, 10));
            Assert.IsFalse(rules.HasFallen(5, true, 10));
            Assert.IsTrue(rules.HasFallen(4.9f, true, 10));
            Assert.IsFalse(rules.CanFinish(-.3f, 0));
            Assert.IsFalse(rules.CanFinish(0, -2));
            Assert.IsTrue(rules.CanFinish(.29f, 1.9f));
        }

        [Test]
        public void InspectorChangeAppliesOnNextAttemptAndResetsRecords()
        {
            var asset = AssetDatabase.LoadAssetAtPath<CircuitProfile>("Assets/ControllerFusion/Resources/CircuitProfile.asset");
            Assert.IsNotNull(asset);
            var copy = Object.Instantiate(asset);
            try
            {
                var data = new SerializedObject(copy);
                var distance = data.FindProperty("startDistance");
                distance.floatValue = .2f;
                data.ApplyModifiedPropertiesWithoutUndo();
                var run = new CircuitSession();
                run.Restart(CircuitMode.Full, copy.Capture(), 0);
                distance.floatValue = 1.2f;
                data.ApplyModifiedPropertiesWithoutUndo();
                Assert.IsTrue(run.TryStart(1, .3f));
                Assert.IsTrue(run.TryFinish(2));
                run.Restart(CircuitMode.Full, copy.Capture(), 3);
                Assert.IsNull(run.BestSeconds);
                Assert.IsFalse(run.TryStart(4, .3f));
                Assert.IsTrue(run.TryStart(5, 1.2f));
            }
            finally { Object.DestroyImmediate(copy); }
        }
    }
}
