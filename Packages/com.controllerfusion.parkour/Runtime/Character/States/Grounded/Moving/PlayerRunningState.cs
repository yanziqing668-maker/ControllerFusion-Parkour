namespace ControllerFusion
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using UnityEngine;

    public class PlayerRunningState : PlayerMovingState
    {
        private float startTime;

        private PlayerSprintData sprintData;
        public PlayerRunningState(PlayerMovementStateMachine playerMovementStateMachine) : base(playerMovementStateMachine)
        {
            sprintData = movementData.SprintData;
        }

        public override void Enter()
        {

            stateMachine.ReusableData.MovementSpeedModifier = movementData.RunData.SpeedModifier;

            base.Enter();

            StartAnimation(AnimationFlag.Run);

            stateMachine.ReusableData.CurrentJumpForce = airborneData.JumpData.MediumForce;

            startTime = Time.time;
        }

        public override void Exit()
        {
            base.Exit();

            StopAnimation(AnimationFlag.Run);
        }

        public override void Update()
        {
            base.Update();

            if(!stateMachine.ReusableData.ShouldWalk)
            {
                return;
            }

            if(Time.time < startTime + sprintData.RunContinueTimeBeforeWalk)
            {
                return;
            }

            StopRunning();

        }

        private void StopRunning()
        {
            if(stateMachine.ReusableData.MovementInput == Vector2.zero)
            {
                stateMachine.ChangeState(stateMachine.IdelingState);
                return;
            }

            stateMachine.ChangeState(stateMachine.WalkingState);
        }

        protected override void OnMovementCanceled()
        {
            stateMachine.ChangeState(stateMachine.MediumStoppingState);

            base.OnMovementCanceled();
        }

    }
}
