namespace ControllerFusion
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using UnityEngine;

    public class PlayerHardLandingState : PlayerLandingState
    {
        // Reuse the same delegates across state transitions.
        private readonly System.Action movementStartedCallback;

        public PlayerHardLandingState(PlayerMovementStateMachine playerMovementStateMachine) : base(playerMovementStateMachine)
        {
            movementStartedCallback = OnMovementStarted;
        }

        public override void Enter()
        {
            stateMachine.ReusableData.MovementSpeedModifier = 0f;

            base.Enter();

            StartAnimation(AnimationFlag.HardLanding);

            stateMachine.Player.Input.LandingLocked = true;

            ResetVelocity();
        }

        public override void Exit()
        {
            base.Exit();

            StopAnimation(AnimationFlag.HardLanding);

            stateMachine.Player.Input.LandingLocked = false;

        }
        public override void PhysicsUpdate()
        {
            base.PhysicsUpdate();

            if (!IsMovingHorizontally())
            {
                return;
            }

            ResetVelocity();
        }
        public override void OnAnimationExitEvent()
        {

            stateMachine.Player.Input.LandingLocked = false;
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

        protected override void OnMove()
        {
            if (stateMachine.ReusableData.ShouldWalk)
            {
                return;
            }

            stateMachine.ChangeState(stateMachine.RunningState);
        }

        protected override void OnJumpStarted()
        {

        }

        private void OnMovementStarted()
        {
            OnMove();
        }

    }
}
