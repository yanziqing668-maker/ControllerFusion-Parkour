namespace ControllerFusion
{
    using System.Collections;
    using System.Collections.Generic;
    using UnityEngine;

    public class PlayerRollingState : PlayerLandingState
    {

        private float rollAge;
        private PlayerRollData rollData;
        public PlayerRollingState(PlayerMovementStateMachine playerMovementStateMachine) : base(playerMovementStateMachine)
        {
            rollData = movementData.RollData;
        }

        public override void Enter()
        {
            stateMachine.CaptureCarry();
            rollAge = 0;
            stateMachine.ReusableData.MovementSpeedModifier = rollData.SpeedModifier;

            base.Enter();

            StartAnimation(AnimationFlag.Roll);

            stateMachine.ReusableData.ShouldSprint = false;
        }
        public override void Exit()
        {
            base.Exit();

            StopAnimation(AnimationFlag.Roll);
        }

        public override void PhysicsUpdate()
        {
            rollAge += Time.fixedDeltaTime;
            base.PhysicsUpdate();

            if(stateMachine.ReusableData.MovementInput != Vector2.zero)
            {
                return;
            }
            RotateTowardsTargetRotation();
        }

        internal float CarrySpeed(float normal)
        {
            var flow = stateMachine.Flow;
            if (normal <= 0 || !flow.SprintHeld || !flow.Moving || flow.EntrySpeed <= normal) return normal;
            return stateMachine.Player.Momentum.Roll(flow.EntrySpeed, normal, rollAge);
        }

        public override void OnAnimationTransitionEvent()
        {
            if (stateMachine.ResumeStride()) stateMachine.ChangeState(stateMachine.JumpingState);
        }

        protected override void OnJumpStarted()
        {

        }

    }
}
