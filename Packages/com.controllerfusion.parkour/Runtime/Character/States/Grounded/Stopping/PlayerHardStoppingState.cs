namespace ControllerFusion
{
    using System.Collections;
    using System.Collections.Generic;
    using UnityEngine;

    public class PlayerHardStoppingState : PlayerStoppingState
    {
        public PlayerHardStoppingState(PlayerMovementStateMachine playerMovementStateMachine) : base(playerMovementStateMachine)
        {
        }

        public override void Enter()
        {
            base.Enter();

            StartAnimation(AnimationFlag.HardStop);

            stateMachine.ReusableData.MovementDecelerationForce = movementData.StopData.HardDecelerationForce;

            stateMachine.ReusableData.CurrentJumpForce = airborneData.JumpData.StrongForce;
        }

        public override void Exit()
        {
            base.Exit();

            StopAnimation(AnimationFlag.HardStop);
        }

        protected override void OnMove()
        {
            // Opposite keys can briefly cancel each other. Resume a held sprint
            // without spending another dash or waiting for a second Hold event.
            if (stateMachine.Player.Input.SprintHeld)
            {
                stateMachine.ChangeState(stateMachine.SprintingState);
                return;
            }

            if(stateMachine.ReusableData.ShouldWalk)
            {
                return;
            }

            stateMachine.ChangeState(stateMachine.RunningState);
        }

    }
}
