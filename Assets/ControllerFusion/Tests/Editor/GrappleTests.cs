using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ControllerFusion.Tests
{
    public sealed class GrappleTests
    {
        [Test]
        public void ExistingProfileKeepsBothCatchWindowsAndAddsGrapple()
        {
            var profile = AssetDatabase.LoadAssetAtPath<FusionMovementProfile>(
                "Packages/com.controllerfusion.parkour/Runtime/Configuration/FusionMovement_Default.asset");
            var run = profile.CatchReach(false);
            var wall = profile.CatchReach(true);
            Assert.That(run.Allows(.93f, 1.28f, 1.96f));
            Assert.That(!run.Allows(.94f, 1.28f, 1.96f));
            Assert.That(wall.Allows(1.14f, 1.26f, 2.04f));
            Assert.That(!wall.Allows(1.14f, 1.26f, 2.05f));
            Assert.That(profile.Grapple.range, Is.GreaterThan(20));
            var control = new FusionControl();
            using (control.Block(FusionAbility.All)) Assert.That(!control.Allows(FusionAbility.Grapple));
            using (control.Block(FusionAbility.Grapple)) Assert.That(control.Allows(FusionAbility.WallRun));
        }

        [Test]
        public void BoardAcceptsGrappleAndRejectsUnknownPose()
        {
            var board = new FrameCore.Board(4);
            FrameCore.Publish Send(FrameCore.Pose pose) => board.Write(new FrameCore.Sample(board.Generation,
                1, 1, .02, FrameCore.Valid.Decision, choice: new FrameCore.Decision(pose, 1)));
            Assert.That(Send(FrameCore.Pose.Grappling), Is.EqualTo(FrameCore.Publish.Accepted));
            Assert.That(Send(FrameCore.Pose.Count), Is.EqualTo(FrameCore.Publish.Invalid));
        }

        [Test]
        public void GroundLaunchPreservesFasterApproachAndLateralSpeed()
        {
            var launch = GrappleSwing.Launch(new Vector3(3, 0, 14), new Vector3(0, 9, 15), new GrappleSettings());
            Assert.That(launch.z, Is.EqualTo(14).Within(.001f));
            Assert.That(launch.x, Is.EqualTo(3).Within(.001f));
            Assert.That(launch.y, Is.GreaterThan(0));
        }

        [TestCase(.02f)]
        [TestCase(.01f)]
        [TestCase(.0333333f)]
        public void SwingTakesUpSlackClimbsPastAnchorAndStaysBounded(float dt)
        {
            var settings = new GrappleSettings();
            Vector3 delta = new Vector3(0, 9, 17);
            Vector3 velocity = GrappleSwing.Launch(Vector3.zero, delta, settings);
            float length = delta.magnitude;
            var gravity = Vector3.down * 9.81f;
            for (float time = 0; time < 2.5f; time += dt)
            {
                float previous = length;
                velocity = GrappleSwing.Step(delta, velocity, Vector3.zero, gravity, time, dt, settings, ref length)
                    + gravity * dt;
                delta -= velocity * dt;
                Assert.That(delta.magnitude, Is.LessThanOrEqualTo(length + .001f));
                Assert.That(length, Is.LessThanOrEqualTo(previous));
                Assert.That(velocity.magnitude, Is.LessThanOrEqualTo(settings.speedLimit + .001f));
                if (delta.z < -2 && velocity.y > 2 && velocity.z > 8) return;
            }
            Assert.Fail("Expected a forward, rising release window after passing under the beam.");
        }

        [Test]
        public void MovingAnchorMustStayInsideReachableCableLength()
        {
            var settings = new GrappleSettings { speedLimit = 20 };
            Assert.That(GrappleSwing.CanReach(10.3f, 10, .02f, settings));
            Assert.That(!GrappleSwing.CanReach(10.5f, 10, .02f, settings));
            Assert.That(!GrappleSwing.CanReach(37, 37, .02f, settings));
        }

        [Test]
        public void CableNeverPushesAwayOrCancelsFreeInwardTravel()
        {
            float length = 12;
            Vector3 velocity = new Vector3(4, 3, 0);
            var result = GrappleSwing.Step(Vector3.up * 10, velocity, Vector3.zero, Vector3.zero,
                2, .02f, new GrappleSettings(), ref length);
            Assert.That(result, Is.EqualTo(velocity));
            Assert.That(length, Is.EqualTo(10));
        }

        [Test]
        public void CameraAssistFindsHighBeamButRejectsObstructionAndTriggers()
        {
            var origin = new Vector3(1200, 200, -700);
            var view = new GameObject("Test view");
            var target = new GameObject("Test beam");
            var block = new GameObject("Test parapet");
            try
            {
                view.transform.position = origin + new Vector3(0, 2, -4);
                target.transform.position = origin + new Vector3(0, 9, 16);
                var box = target.AddComponent<BoxCollider>();
                box.size = new Vector3(6, 1, 4);
                var settings = new GrappleSettings();
                Physics.SyncTransforms();
                Assert.That(GrappleProbe.TryFind(origin, view.transform, 1, settings, out var hit));
                Assert.That(hit.collider, Is.EqualTo(box));
                Assert.That(hit.normal.y, Is.LessThan(-.9f));
                Assert.That(GrappleProbe.Clear(origin + Vector3.forward * 20, hit.point, 1));
                settings.aimAssist = 0;
                Assert.That(!GrappleProbe.TryFind(origin, view.transform, 1, settings, out _));
                settings.aimAssist = 32;
                block.transform.position = origin + Vector3.forward * 1.5f;
                var barrier = block.AddComponent<BoxCollider>();
                barrier.size = new Vector3(4, 3, .3f);
                Physics.SyncTransforms();
                Assert.That(!GrappleProbe.TryFind(origin, view.transform, 1, settings, out _));
                barrier.enabled = false;
                target.transform.position += Vector3.right * 4;
                Physics.SyncTransforms();
                Assert.That(GrappleProbe.TryFind(origin, view.transform, 1, settings, out _));
                settings.sideAssist = 0;
                Assert.That(!GrappleProbe.TryFind(origin, view.transform, 1, settings, out _));
                settings.sideAssist = 11;
                box.isTrigger = true;
                Assert.That(!GrappleProbe.TryFind(origin, view.transform, 1, settings, out _));
            }
            finally
            {
                Object.DestroyImmediate(block);
                Object.DestroyImmediate(view);
                Object.DestroyImmediate(target);
            }
        }
    }
}
