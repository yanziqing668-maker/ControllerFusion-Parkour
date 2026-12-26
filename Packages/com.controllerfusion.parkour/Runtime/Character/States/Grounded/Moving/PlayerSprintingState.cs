namespace ControllerFusion
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using UnityEngine;

    public class PlayerSprintingState : PlayerMovingState
    {
        private PlayerSprintData sprintData;

        private float startTime;

        private bool keepSprinting;

        private bool shouldResetSprintState;
        // Reuse the same delegates across state transitions.
        private readonly System.Action sprintPerformedCallback;

        public PlayerSprintingState(PlayerMovementStateMachine playerMovementStateMachine) : base(playerMovementStateMachine)
        {
            sprintPerformedCallback = OnSprintPerformed;
            sprintData = movementData.SprintData;
        }

        public override void Enter()
        {
            stateMachine.ReusableData.MovementSpeedModifier = sprintData.SpeedModifier;

            base.Enter();

            StartAnimation(AnimationFlag.Sprint);

            stateMachine.ReusableData.CurrentJumpForce = airborneData.JumpData.StrongForce;

            shouldResetSprintState = true;

            startTime = Time.time;
        }

        public override void Exit()
        {
            base.Exit();

            StopAnimation(AnimationFlag.Sprint);

            if ( shouldResetSprintState )
            {
                keepSprinting = false;

                stateMachine.ReusableData.ShouldSprint = false;
            }

        }

        public override void Update()
        {
            base.Update();

            // A Hold interaction can perform before this state starts listening, or
            // after its grace period. Honour the physical key while it is still down.
            if (stateMachine.Player.Input.SprintHeld)
                return;
            if (keepSprinting)
            {
                return;
            }

            if(Time.time < startTime + sprintData.SprintContinueTimeBeforeRun)
            {

                return;
            }

            StopSprinting();

        }

        private void StopSprinting()
        {

            if(stateMachine.ReusableData.MovementInput == Vector2.zero)
            {
                stateMachine.ChangeState(stateMachine.IdelingState);
                return;
            }

            stateMachine.ChangeState(stateMachine.RunningState);
        }

        protected override void AddInputActionsCallbacks()
        {
            base.AddInputActionsCallbacks();

            stateMachine.Player.Input.SprintPerformed += sprintPerformedCallback;
        }

        protected override void RemoveInputActionsCallbacks()
        {
            base.RemoveInputActionsCallbacks();

            stateMachine.Player.Input.SprintPerformed -= sprintPerformedCallback;
        }

        protected override void OnFall()
        {
            shouldResetSprintState = false;

            base.OnFall();
        }

        protected override void OnJumpStarted()
        {
            shouldResetSprintState = false;

            base.OnJumpStarted();
        }
        protected override void OnMovementCanceled()
        {
            stateMachine.ChangeState(stateMachine.HardStoppingState);

            base.OnMovementCanceled();
        }
        private void OnSprintPerformed()
        {
            keepSprinting = true;

            stateMachine.ReusableData.ShouldSprint = true;
        }

    }
}
