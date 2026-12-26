namespace ControllerFusion
{
    using System.Collections;
    using System.Collections.Generic;
    using UnityEngine;

    public class PlayerMovingState : PlayerGroundedState
    {
        public PlayerMovingState(PlayerMovementStateMachine playerMovementStateMachine) : base(playerMovementStateMachine)
        {
        }

        public override void Enter()
        {
            base.Enter();

            StartAnimation(AnimationFlag.Moving);
        }
        public override void Exit()
        {
            base.Exit();

            StopAnimation(AnimationFlag.Moving);
        }
    }
}
