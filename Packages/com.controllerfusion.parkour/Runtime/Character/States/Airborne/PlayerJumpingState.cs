namespace ControllerFusion
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using UnityEngine;

    public class PlayerJumpingState : PlayerAirborneState
    {
        private PlayerJumpData JumpData;
        private bool shouldKeepRotating;

        private bool canStartFalling;
        private WallContact pendingWallContact;
        private float wallLift, takeoffTime;
        internal bool AimingForBar { get; private set; }
        internal float BarFlightSeconds { get; private set; }
        internal float CrossingSeconds { get; private set; }
        internal int WallAnimation { get; private set; }
        internal bool HasLeftGround => canStartFalling;

        internal void StartWallJump(WallContact contact, bool chained)
        {
            pendingWallContact = contact;
            // The first kick gains height. Later kicks cross the lane without climbing past its rim.
            wallLift = chained ? 1.4f : 5.8f;
            stateMachine.ChangeState(this);
        }

        public PlayerJumpingState(PlayerMovementStateMachine playerMovementStateMachine) : base(playerMovementStateMachine)
        {
            JumpData = airborneData.JumpData;
        }

        public override void Enter()
        {
            base.Enter();

            stateMachine.ReusableData.MovementSpeedModifier = 0f;

            stateMachine.ReusableData.MovementDecelerationForce = JumpData.DecelerationForce;

            if (pendingWallContact.Surface != null)
            {
                WallContact contact = pendingWallContact;
                pendingWallContact = default;
                WallAnimation = 2 * contact.Side;
                stateMachine.Player.Motor.Execute(MotionCommand.RotateTo(Quaternion.LookRotation(contact.Tangent)));
                if (contact.Surface.TryLaunch(stateMachine.Player.Motion.Position,contact,out var launch,out float seconds))
                {
                    AimingForBar = true;
                    BarFlightSeconds = seconds;
                    stateMachine.Player.Motor.Execute(MotionCommand.SetVelocity(launch));
                    return;
                }
                // Keep the crossing time stable. Only carry momentum along the wall.
                float along = Vector3.Dot(GetPlayerHorizontalVelocity(), contact.Tangent);
                float speed = stateMachine.Player.Momentum.Kick(2.6f, along);
                float across=contact.Surface.TransferSpeed;
                bool wide=across>0;
                takeoffTime = Time.time;
                CrossingSeconds = wide ? contact.Surface.TransferSeconds : 0;
                float lift = CrossingSeconds > 0
                    ? 1.32f / CrossingSeconds - .5f * Physics.gravity.y * (CrossingSeconds + Time.fixedDeltaTime)
                    : 5.2f;
                stateMachine.Player.Motor.Execute(MotionCommand.SetVelocity(
                    contact.Normal * (wide ? across : 5.8f) + contact.Tangent * (wide ? contact.Surface.TransferAlong : speed)
                    + Vector3.up * (wide ? lift : wallLift)));
                return;
            }

            shouldKeepRotating = stateMachine.ReusableData.MovementInput != Vector2.zero;
            Jump();
        }

        public override void Exit()
        {
            base.Exit();

            SetBaseRotationData();

            canStartFalling = false;
            AimingForBar = false;
            BarFlightSeconds = 0;
            CrossingSeconds = 0;
            WallAnimation = 0;
        }

        public override void PhysicsUpdate()
        {
            base.PhysicsUpdate();

            if (WallAnimation != 0)
                return;

            SteerInAir();
            if (shouldKeepRotating)
            {
                RotateTowardsTargetRotation();
            }

            if (IsMovingUp())
            {
                DecelerateVertically();
            }
        }

        public override void Update()
        {
            base.Update();

            if (!canStartFalling && IsMovingUp(0f))
            {
                canStartFalling = true;
            }

            if(!canStartFalling || GetPlayerVerticalVelocity().y > 0)
            {
                return;
            }
            float remaining = CrossingSeconds > 0 ? CrossingSeconds - Time.time + takeoffTime : 0;
            stateMachine.ChangeState(stateMachine.FallingState);
            if (remaining > 0) stateMachine.FallingState.CarryCrossing(remaining);
        }

        protected override void OnContactWithGround(Collider collider)
        {
            if (WallAnimation == 0 || (!IsMovingUp() && stateMachine.HasWallLandingSupport()))
                base.OnContactWithGround(collider);
        }

        protected override void ResetSprintState()
        {

        }

        private void Jump()
        {
            Vector3 jumpForce = stateMachine.ReusableData.CurrentJumpForce;

            Vector3 jumpDirection = stateMachine.Player.transform.forward;

            if (shouldKeepRotating)
            {
                UpdateTargetRotation(GetMovementInputDirection());

                jumpDirection = GetTargetRotationDirection(stateMachine.ReusableData.CurrentTargetRotation.y);
            }

            if (shouldKeepRotating)
            {
                float forward = Vector3.Dot(GetPlayerHorizontalVelocity(), jumpDirection);
                var policy = stateMachine.Player.Momentum;
                jumpForce.x = policy.Jump(jumpForce.x, forward);
                jumpForce.z = policy.Jump(jumpForce.z, forward);
            }
            jumpForce.x *= jumpDirection.x;
            jumpForce.z *= jumpDirection.z;

            Vector3 capsuleColliferCenterInWorldSpace = stateMachine.Player.ColliderUtility.CapsuleColliderData.Collider.bounds.center;

            Ray downwardsRayFromCapsuleCenter = new Ray(capsuleColliferCenterInWorldSpace, Vector3.down);

            if(Physics.Raycast(downwardsRayFromCapsuleCenter, out RaycastHit hit, JumpData.JumpToGroundRayDistance, stateMachine.Player.LayerData.GroundLayer, QueryTriggerInteraction.Ignore))
            {
                float groundAngle = Vector3.Angle(hit.normal, -downwardsRayFromCapsuleCenter.direction);

                if (IsMovingUp())
                {
                    float forceModifier = JumpData.JumpForceModifierOnSlopeUpwards.Evaluate(groundAngle);
                    jumpForce.x *= forceModifier;
                    jumpForce.z *= forceModifier;
                }
                if (IsMovingDown())
                {
                    float forceModifier = JumpData.JumpForceModifierOnSlopeDownwards.Evaluate(groundAngle);
                    jumpForce.y *= forceModifier;
                }
            }

            ResetVelocity();

            stateMachine.Player.Motor.Execute(MotionCommand.ChangeVelocity(jumpForce));
        }

        protected override void OnMovementCanceled()
        {

        }

    }
}
