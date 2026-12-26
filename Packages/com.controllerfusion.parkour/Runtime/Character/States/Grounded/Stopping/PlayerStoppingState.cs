namespace ControllerFusion
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using UnityEngine;

    public class PlayerStoppingState : PlayerGroundedState
    {
        // Reuse the same delegates across state transitions.
        private readonly System.Action movementStartedCallback;

        public PlayerStoppingState(PlayerMovementStateMachine playerMovementStateMachine) : base(playerMovementStateMachine)
        {
            movementStartedCallback = OnMovementStarted;
        }

        private float elapsed, entrySpeed;
        public override void Enter()
        {

            stateMachine.ReusableData.MovementSpeedModifier = 0f;

            elapsed = 0;
            entrySpeed = GetPlayerHorizontalVelocity().magnitude;
            SetBaseCameraRecenteringData();

            base.Enter();

            StartAnimation(AnimationFlag.Stopping);

        }
        public override void Exit()
        {
            base.Exit();

            StopAnimation(AnimationFlag.Stopping);
        }
        public override void PhysicsUpdate()
        {
            base.PhysicsUpdate();

            RotateTowardsTargetRotation();

            if (stateMachine.Player.GroundPreview is { } preview)
            {
                elapsed += Time.fixedDeltaTime;
                var velocity = GetPlayerHorizontalVelocity();
                float limit = entrySpeed * Mathf.Clamp01(preview.Brake(elapsed));
                // Never restore velocity lost against geometry. Keep gravity and contacts intact.
                stateMachine.Player.Motor.Execute(MotionCommand.ChangeVelocity(
                    Vector3.ClampMagnitude(velocity, limit) - velocity));
                return;
            }
            if (IsMovingHorizontally()) DecelerateHrizontally();
        }

        public override void OnAnimationTransitionEvent()
        {

            stateMachine.ChangeState(stateMachine.IdelingState);

        }

        protected override void AddInputActionsCallbacks()
        {
            base.AddInputActionsCallbacks();

            stateMachine.Player.Input.MovementStarted += movementStartedCallback;
        }

        protected override void RemoveInputActionsCallbacks()
        {
            base.RemoveInputActionsCallbacks();

            stateMachine.Player.Input.MovementStarted -= movementStartedCallback;
        }

        private void OnMovementStarted()
        {
            OnMove();
        }

    }
}
