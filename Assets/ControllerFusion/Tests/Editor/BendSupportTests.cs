using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace ControllerFusion.Tests
{
    public sealed class BendSupportTests
    {
        // Exercise the production recovery ray without exposing a new public gameplay API.
        private delegate bool Confirm(MotionSnapshot motion, WallContact previous, out WallContact contact);
        private const int Layer = 29;
        private readonly Vector3 origin = new Vector3(500, 500, 500);
        private GameObject actor, wall, other;
        private WallTraversalSurface surface;
        private WallContact previous;
        private WallContactProbe probe;
        private Confirm confirm;

        private MotionSnapshot Pose(float z) =>
            new MotionSnapshot(origin + Vector3.forward * z, Vector3.forward * 10, Quaternion.identity);

        private GameObject Panel(float z)
        {
            var panel = new GameObject("Bend support fixture") { layer = Layer };
            panel.transform.position = origin + new Vector3(.65f, 0, z);
            panel.AddComponent<BoxCollider>().size = new Vector3(.2f, 4, 2);
            panel.AddComponent<WallTraversalSurface>();
            return panel;
        }

        [SetUp]
        public void SetUp()
        {
            actor = new GameObject("Probe fixture");
            var capsule = actor.AddComponent<CapsuleCollider>();
            capsule.enabled = false;
            capsule.radius = .4f;
            probe = new WallContactProbe(capsule, 1 << Layer);
            wall = Panel(0);
            surface = wall.GetComponent<WallTraversalSurface>();
            surface.ConfigureBend(origin + Vector3.right * 48.55f, 48, Vector3.forward, 3);
            Physics.SyncTransforms();
            Assert.IsTrue(probe.TryStartRun(Pose(0), Vector3.forward, null, null, out previous));
            var method = typeof(WallContactProbe).GetMethod("TryConfirmBend",
                BindingFlags.Instance | BindingFlags.NonPublic);
            confirm = (Confirm)method.CreateDelegate(typeof(Confirm), probe);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(other);
            Object.DestroyImmediate(wall);
            Object.DestroyImmediate(actor);
        }

        [Test]
        public void ForwardRayRequiresRealSupport()
        {
            Assert.IsTrue(confirm(Pose(0), previous, out var hit));
            Assert.AreSame(surface, hit.Surface);
            Assert.IsFalse(confirm(Pose(1.1f), previous, out _));
        }

        [Test]
        public void NeighbourCannotExtendCurrentRun()
        {
            other = Panel(2.1f);
            Physics.SyncTransforms();
            Assert.IsTrue(probe.TryStartRun(Pose(2.1f), Vector3.forward, null, null, out _));
            Assert.IsFalse(confirm(Pose(2.1f), previous, out _));
        }

        [Test]
        public void DisabledWallCannotRecover()
        {
            surface.enabled = false;
            Assert.IsFalse(confirm(Pose(0), previous, out _));
        }

        [Test]
        public void FlatWallCannotRecover()
        {
            surface.ConfigureBend(origin, 0, Vector3.forward, 3);
            Assert.IsFalse(confirm(Pose(0), previous, out _));
        }
    }
}
