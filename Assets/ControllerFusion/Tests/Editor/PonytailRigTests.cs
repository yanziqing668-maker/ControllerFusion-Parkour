using ControllerFusion.Samples;
using NUnit.Framework;
using UnityEngine;

namespace ControllerFusion.Tests
{
    public sealed class PonytailRigTests
    {
        Transform head, tie, tip;

        [SetUp]
        public void Build()
        {
            head = new GameObject("Head").transform;
            head.rotation = Quaternion.Euler(24, 55, 12);
            tip = head;
            foreach (int id in new[] {31, 40, 41, 42})
            {
                var joint = new GameObject("Bip" + id).transform;
                joint.SetParent(tip, false);
                joint.position = tip.position - head.up * .06f;
                joint.localRotation = Quaternion.Euler(0, 180, id == 41 ? 162 : 24);
                if (id == 31) tie = joint;
                tip = joint;
            }
        }

        [TearDown]
        public void Release() => Object.DestroyImmediate(head.gameObject);

        [Test]
        public void WholeChainSwingsBothWaysInHeadSpaceWithoutMovingTieOrStretching()
        {
            var rig = PonytailRig.Bind(head);
            var original = tip.position;
            var pivot = tie.position;
            var angle = new Vector2(25, 52);
            rig.Apply(angle, angle, angle);
            var right = tip.position;
            for (int i = 0; i < 60; ++i) rig.Apply(angle, angle, angle);
            Assert.Less(Vector3.Distance(right, tip.position), .00001f);
            angle.y *= -1;
            rig.Apply(angle, angle, angle);
            Assert.Greater(Vector3.Dot(right - tip.position, head.right), .18f);
            Assert.Less(Vector3.Dot(tip.position - original, head.forward), -.025f);
            Assert.Less(Vector3.Distance(pivot, tie.position), .00001f);
            Assert.AreEqual(.06f, tip.localPosition.magnitude, .00001f);
            rig.Restore();
            Assert.Less(Vector3.Distance(original, tip.position), .00001f);
        }

        [Test]
        public void MissingTipSkipsOnlyTheHair()
        {
            tip.name = "Other";
            Assert.IsNull(PonytailRig.Bind(head));
        }

        [Test]
        public void FootExchangeReversesSwayAndStoppingLetsItSettle()
        {
            var style = new FollowStyle();
            var left = style.Sample(.7f, 10);
            var right = style.Sample(-.7f, 10);
            Assert.AreEqual(-left.x, right.x);
            Assert.AreEqual(left.y, right.y);
            Assert.Less(style.Sample(0, 10).y, 0);
            var spring = new SwingSpring();
            for (int i = 0; i < 16; i++) spring.Step(left, 32, .57f, 1f / 120);
            Assert.Greater(spring.angle.x, .8f);
            for (int i = 0; i < 60; i++) spring.Step(style.Sample(.7f, 0), 32, .57f, 1f / 120);
            Assert.Less(spring.angle.magnitude, .001f);
        }
    }
}
