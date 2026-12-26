using ControllerFusion.Samples;
using NUnit.Framework;
using UnityEngine;

namespace ControllerFusion.Tests
{
    public sealed class CoatRigTests
    {
        Transform hip;

        [SetUp]
        public void Build()
        {
            hip = new GameObject("Hips").transform;
            for (int i = 0; i < CoatRig.Columns; ++i)
            {
                Transform parent = hip;
                foreach (int depth in new[] { 0, 2, 6, 9 })
                {
                    var bone = new GameObject($"Q_{depth}_{i}").transform;
                    bone.SetParent(parent, false);
                    bone.localPosition = depth == 0 ? Vector3.back * .1f : Vector3.down * .1f;
                    bone.localRotation = Quaternion.AngleAxis(12, Vector3.up);
                    parent = bone;
                }
            }
        }

        [TearDown]
        public void Release() => Object.DestroyImmediate(hip.gameObject);

        [Test]
        public void SparseChainsBendWithoutStretchOrAccumulatedRotation()
        {
            var strip = CoatRig.Bind(hip)[0];
            Transform belt = hip.GetChild(0), tip = belt.GetChild(0).GetChild(0).GetChild(0);
            var originalBelt = belt.localRotation;
            var originalTip = tip.position;
            var originalRotation = tip.rotation;
            strip.Apply(new Vector2(16, 0), new Vector2(34, 0));
            Vector3 displaced = tip.position;
            Assert.Less(displaced.z, originalTip.z - .04f);
            Assert.AreEqual(34, Quaternion.Angle(originalRotation, tip.rotation), .05f);
            for (int i = 0; i < 20; ++i) strip.Apply(new Vector2(16, 0), new Vector2(34, 0));
            Assert.Less(Vector3.Distance(displaced, tip.position), .00001f);
            Assert.AreEqual(originalBelt, belt.localRotation);
            Assert.AreEqual(.1f, tip.localPosition.magnitude, .00001f);
            strip.Restore();
            Assert.Less(Vector3.Distance(originalTip, tip.position), .00001f);
            Assert.Less(Quaternion.Angle(originalRotation, tip.rotation), .05f);
        }

        [Test]
        public void MissingStripLeavesTheWholeRigUntouched()
        {
            var tip = hip.GetChild(0).GetChild(0).GetChild(0);
            Vector3 before = tip.position;
            hip.GetChild(7).name = "Accessory";
            Assert.IsNull(CoatRig.Bind(hip));
            Assert.AreEqual(before, tip.position);
        }
    }
}
