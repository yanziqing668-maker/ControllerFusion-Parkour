using System.Reflection;
using System.Runtime.Serialization;
using NUnit.Framework;

namespace ControllerFusion.Tests
{
    public sealed class CurrentPoseTests
    {
        [Test]
        public void HangBindingsKeepExistingAnimatorPaths()
        {
            var profile = UnityEngine.ScriptableObject.CreateInstance<FusionTraversalAnimationProfile>();
            try
            {
                foreach (var name in new[] { "Catch", "Idle", "Left", "Right", "Drop", "Backflip", "PullUp" })
                    CollectionAssert.Contains(profile.RequiredStates, "Base Layer.Hang." + name);
                CollectionAssert.DoesNotContain(profile.RequiredStates, "Base Layer.Hang.Rise");
            }
            finally { UnityEngine.Object.DestroyImmediate(profile); }
        }

        // The query must depend only on state identity. Deliberately omit player, scene,
        // input and animation dependencies so a new dependency fails this contract.
        [TestCase(null, MotionPose.Other)]
        [TestCase("PlayerHangingState", MotionPose.Hanging)]
        [TestCase("PlayerWallRunningState", MotionPose.WallRunning)]
        [TestCase("BarSwingState", MotionPose.Gripping)]
        [TestCase("PlayerGrapplingState", MotionPose.Grappling)]
        [TestCase("PlayerLowClimbingState", MotionPose.LowClimbing)]
        [TestCase("PlayerHighClimbingState", MotionPose.HighClimbing)]
        [TestCase("SlideState", MotionPose.Sliding)]
        [TestCase("PlayerDashingState", MotionPose.Dashing)]
        [TestCase("PlayerFallingState", MotionPose.Falling)]
        [TestCase("PlayerHardLandingState", MotionPose.HardLanding)]
        [TestCase("PlayerHardStoppingState", MotionPose.HardStopping)]
        [TestCase("PlayerIdlingState", MotionPose.Idling)]
        [TestCase("PlayerJumpingState", MotionPose.Jumping)]
        [TestCase("PlayerLightLandingState", MotionPose.LightLanding)]
        [TestCase("PlayerLightStoppingState", MotionPose.LightStopping)]
        [TestCase("PlayerMediumStoppingState", MotionPose.MediumStopping)]
        [TestCase("PlayerRollingState", MotionPose.Rolling)]
        [TestCase("PlayerRunningState", MotionPose.Running)]
        [TestCase("PlayerSprintingState", MotionPose.Sprinting)]
        [TestCase("PlayerVaultState", MotionPose.Vault)]
        [TestCase("PlayerWalkingState", MotionPose.Walking)]
        public void ReadsLiveStateWithoutRequiringPublishedFrame(string name, MotionPose expected)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var type = typeof(PlayerMovementStateMachine);
            var machine = FormatterServices.GetUninitializedObject(type);
            if (name != null)
            {
                var state = type.Assembly.GetType("ControllerFusion." + name, true);
                typeof(StateMachine).GetField("currentState", flags)
                    .SetValue(machine, FormatterServices.GetUninitializedObject(state));
            }
            Assert.AreEqual(expected, type.GetProperty("CurrentPose", flags).GetValue(machine));
        }
    }
}
