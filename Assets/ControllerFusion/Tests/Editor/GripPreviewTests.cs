using ControllerFusion.Samples;
using NUnit.Framework;
using UnityEngine;

namespace ControllerFusion.Tests
{
    public sealed class GripPreviewTests
    {
        private SwingBar bar;
        private BoxCollider box;

        [SetUp]
        public void SetUp()
        {
            bar = new GameObject("Crossbar").AddComponent<SwingBar>();
            bar.FreeSwing = true;
            box = bar.GetComponent<BoxCollider>();
            box.size = new Vector3(4, .1f, .1f);
            box.isTrigger = true;
            bar.transform.position = new Vector3(0, 1.6f, .8f);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(bar.gameObject);

        private GripPreview Sample(Vector3 position, Vector3 direction, float fall = 0)
        {
            GripPreview preview = default;
            preview.Consider(box, bar, position, direction, 10, fall);
            return preview;
        }

        [TestCase(25f)]
        [TestCase(-25f)]
        [TestCase(155f)]
        [TestCase(180f)]
        public void HandsStayOnRealAxisWhenApproachingFromEitherSide(float yaw)
        {
            box.center = new Vector3(.2f, .05f, -.1f);
            bar.transform.localScale = new Vector3(-1.2f, 1, 1);
            bar.transform.rotation = Quaternion.Euler(0, 37, 0);
            var center = bar.transform.TransformPoint(box.center);
            var dir = bar.transform.rotation * Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            var facing = bar.transform.forward * Mathf.Sign(Vector3.Dot(dir, bar.transform.forward));
            var at = center + bar.transform.right * .3f;
            var sample = Sample(at - facing * .8f - Vector3.up * 1.6f, dir);
            Assert.That(sample.Weight, Is.EqualTo(.85f).Within(.0001f));
            Assert.That(Vector3.Distance(sample.Anchor, at), Is.LessThan(.0001f));
            Assert.That(Vector3.Dot(sample.Right, Vector3.Cross(Vector3.up, dir)), Is.GreaterThan(.88f));
            foreach (int side in new[] { -1, 1 })
            {
                var wrist = sample.Anchor + sample.Right * (side * GroundContact.CrossbarHalfSpan);
                Assert.That(Vector3.ProjectOnPlane(wrist - center, bar.transform.right).magnitude, Is.LessThan(.0001f));
            }
        }

        [Test]
        public void WallCatchKeepsReachThroughShortLead()
        {
            var position = Vector3.forward * .42f;
            Assert.Zero(Sample(position, Vector3.forward).Weight);
            bar.WallCatch = true;
            Assert.AreEqual(.85f, Sample(position, Vector3.forward).Weight);
            Assert.Zero(Sample(Vector3.forward * .51f, Vector3.forward).Weight);
        }

        [Test]
        public void FastPoleApproachStartsAtZeroInsideScanRange()
        {
            bar.Vertical = true;
            float Weight(float distance)
            {
                bar.transform.position = Vector3.forward * distance;
                GripPreview preview = default;
                preview.Consider(box, bar, Vector3.zero, Vector3.forward, 14.5f, 0);
                return preview.Weight;
            }
            Assert.Zero(Weight(2.45f));
            Assert.That(Weight(2.4f), Is.InRange(.0001f, .01f));
            Assert.That(Weight(1.65f), Is.InRange(.45f, .50f));
            Assert.AreEqual(.94f, Weight(.88f));
        }

        [Test]
        public void RejectsUnreachableGrip()
        {
            Assert.Zero(Sample(Vector3.right * 1.69f, Vector3.forward).Weight);
            Assert.Zero(Sample(Vector3.zero, Quaternion.Euler(0, 30, 0) * Vector3.forward).Weight);
            Assert.Zero(Sample(Vector3.zero, Vector3.forward, -4.1f).Weight);
            bar.transform.rotation = Quaternion.Euler(0, 0, 5);
            Assert.Zero(Sample(Vector3.zero, Vector3.forward).Weight);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void NearbyBarsAreRankedByTravelNotOverlapOrder(bool nearFirst)
        {
            var far = Object.Instantiate(bar, bar.transform.position + Vector3.forward, Quaternion.identity);
            try
            {
                GripPreview preview = default;
                void Add(SwingBar item) => preview.Consider(item.GetComponent<BoxCollider>(), item,
                    Vector3.zero, Vector3.forward, 10, 0);
                Add(nearFirst ? bar : far);
                Add(nearFirst ? far : bar);
                Assert.AreEqual(bar.transform.position, preview.Anchor);
            }
            finally { Object.DestroyImmediate(far.gameObject); }
        }

        [Test]
        public void StraightArmLimitsTwistWithoutDisplacingWristAndSettlesAfterBending()
        {
            CrossbarTwist guard = default;
            var forward = Vector3.forward;
            var axis = new Vector3(.2f, .1f, .9f).normalized;
            var target = Quaternion.AngleAxis(165, axis) * Quaternion.FromToRotation(forward, axis);
            const float dt = 1f / 60;
            guard.Limit(1, forward, Quaternion.identity, false, dt);
            var current = guard.Limit(1, axis, target, true, dt);
            Assert.That(Quaternion.Angle(current, target), Is.EqualTo(120).Within(.05f));
            for (int i = 0; i < 3; i++)
            {
                Assert.That(Vector3.Distance(current * forward, axis), Is.LessThan(.0001f));
                var next = guard.Limit(1, axis, target, false, dt);
                Assert.That(Quaternion.Angle(current, next), Is.LessThan(45.05f));
                current = next;
            }
            Assert.That(Quaternion.Angle(current, target), Is.LessThan(.05f));
        }

        [Test]
        public void RegripCannotInheritArmTwist()
        {
            CrossbarTwist guard = default;
            var axis = Vector3.up;
            var target = Quaternion.AngleAxis(170, axis);
            guard.Limit(1, axis, Quaternion.identity, true, .016f);
            guard.Limit(1, axis, target, true, .016f);
            Assert.AreEqual(target, guard.Limit(2, axis, target, true, .016f));
        }
    }
}
