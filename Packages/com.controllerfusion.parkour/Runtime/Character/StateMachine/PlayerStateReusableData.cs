using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ControllerFusion
{
    public class PlayerStateReusableData
    {
        private readonly FusionInput input;

        internal PlayerStateReusableData(FusionInput input) => this.input = input;

        // Entry callbacks can run during input sampling, before the state's HandleInput hook.
        public Vector2 MovementInput => input.Movement;
        public float MovementSpeedModifier { get; set; } = 1f;
        public float MovementOnSlopesSpeedModifier { get; set; } = 1f;
        public float MovementDecelerationForce { get; set; } = 1f;

        public List<PlayerCameraRecenteringData> BackwardsCameraRecenteringData { get; set; }
        public List<PlayerCameraRecenteringData> SidewaysCameraRecenteringData { get; set; }


        public bool ShouldWalk {  get; set; }
        public bool ShouldSprint {  get; set; }

        private Vector3 currentTargetRotation;
        private Vector3 timeToReachTargetRotation;
        private Vector3 dampedTargetRotationCurrentVelocity;
        private Vector3 dampedTargetRotationPassedTime;

        public ref Vector3 CurrentTargetRotation
        {
            get
            {
                return ref currentTargetRotation;
            }
        }
        public ref Vector3 TimeToReachTargetRotation
        {
            get
            {
                return ref timeToReachTargetRotation;
            }
        }
        public ref Vector3 DampedTargetRotationCurrentVelocity
        {
            get
            {
                return ref dampedTargetRotationCurrentVelocity;
            }
        }
        public ref Vector3 DampedTargetRotationPassedTime
        {
            get
            {
                return ref dampedTargetRotationPassedTime;
            }
        }

        public Vector3 CurrentJumpForce { get; set; }

        public PlayerRotationData RotationData { get; set; }
    }
}
