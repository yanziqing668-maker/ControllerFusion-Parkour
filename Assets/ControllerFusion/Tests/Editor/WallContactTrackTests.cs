using ControllerFusion.Samples;
using NUnit.Framework;
using UnityEngine;

namespace ControllerFusion.Tests
{
    public sealed class WallContactTrackTests
    {
        private static readonly Vector3 High = new Vector3(.42f, -.07f, -.07f);
        private const float Dt = 1f / 60f;
        private WallContactTrack track;

        private void Step(int action, bool hit, Vector3 point = default, float dt = Dt) =>
            track.Step(action, hit, point, Vector3.left * action, dt);
        private Vector3 Bend(Vector3 axis) => track.Bend(axis, Dt);

        [SetUp]
        public void Contact()
        {
            track = default;
            for (int i = 0; i < 8; i++) Step(1, true, High);
            Assert.AreEqual(1f, track.Weight);
        }

        [Test]
        public void SeamHoldsButKickAndLongMissRelease()
        {
            Step(1, false, dt: 1f / 30f);
            Assert.AreEqual(1f, track.Weight);
            Step(1, true, High);
            Step(2, false);
            Assert.Less(track.Weight, 1f);
            Step(1, true, High);
            for (int i = 0; i < 7; i++) Step(1, false);
            Assert.AreEqual(0, track.Side);
            Assert.AreEqual(0f, track.Weight);
        }

        [Test]
        public void OppositeSideMissClearsHistoryAndHitchCannotSnapToFullWeight()
        {
            Step(-1, false);
            Assert.AreEqual(0, track.Side);
            Assert.AreEqual(Vector3.zero, track.Offset);
            Step(-1, true, -High, .15f);
            Assert.AreEqual(-1, track.Side);
            Assert.AreEqual(-High, track.Offset);
            Assert.AreEqual(Vector3.right, track.Normal);
            Assert.That(track.Weight, Is.InRange(.01f, .2f));
        }

        [Test]
        public void TwoProbeDropIsBoundedAndSettles()
        {
            Vector3 low = High + Vector3.down * .28f;
            Step(1, true, low);
            Assert.That(Vector3.Distance(High, track.Offset), Is.InRange(.001f, .034f));
            for (int i = 0; i < 8; i++) Step(1, true, low);
            Assert.AreEqual(low, track.Offset);
        }

        [Test]
        public void ClosingWallKeepsClearanceWhileHeightIsFiltered()
        {
            Vector3 closer = High + Vector3.left * .12f + Vector3.down * .14f;
            Step(1, true, closer);
            Vector3 result = track.Offset;
            Assert.That(result.x, Is.EqualTo(closer.x).Within(.0001f));
            Assert.Greater(result.y, closer.y);
        }

        [Test]
        public void PoleCrossingKeepsUnitBendInPlaneWithoutFlipping()
        {
            Vector3 pole = new Vector3(0, -1, -.65f).normalized;
            Vector3 before = Bend((pole + Vector3.right * .08f).normalized);
            Vector3 on = Bend(pole);
            Vector3 axis = (pole - Vector3.right * .08f).normalized;
            Vector3 after = Bend(axis);
            Assert.That(on.magnitude, Is.EqualTo(1f).Within(.0001f));
            Assert.That(after.magnitude, Is.EqualTo(1f).Within(.0001f));
            Assert.That(Vector3.Dot(axis, after), Is.EqualTo(0f).Within(.0001f));
            Assert.Greater(Vector3.Dot(before, after), .94f);
        }
    }
}
