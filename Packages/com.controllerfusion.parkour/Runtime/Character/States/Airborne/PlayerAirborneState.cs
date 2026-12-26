namespace ControllerFusion
{
    using System.Collections;
    using System.Collections.Generic;
    using UnityEngine;

    public class PlayerAirborneState : PlayerMovementState
    {
        public PlayerAirborneState(PlayerMovementStateMachine playerMovementStateMachine) : base(playerMovementStateMachine)
        {
        }

        public override void Enter()
        {
            base.Enter();

            StartAnimation(AnimationFlag.Airborne);

            ResetSprintState();
        }

        public override void Exit()
        {
            base.Exit();

            StopAnimation(AnimationFlag.Airborne);
        }

        protected override void OnContactWithGround(Collider collider)
        {

            stateMachine.ChangeState(stateMachine.LightLandingState);
        }

        // Only ordinary jumps and free fall opt in. Wall kicks keep their ballistic arc.
        protected void SteerInAir()
        {
            Vector2 input = stateMachine.ReusableData.MovementInput;
            if (input.sqrMagnitude < 0.01f) return;

            Vector3 planar = GetPlayerHorizontalVelocity();
            float speed = planar.magnitude;
            if (speed < 0.1f) return;
            Vector3 direction = Quaternion.Euler(0f, stateMachine.Player.ViewYaw, 0f) *
                new Vector3(input.x, 0f, input.y).normalized;
            float acceleration = Mathf.Max(0, stateMachine.Player.Momentum.airAcceleration);
            Vector3 delta = Vector3.ClampMagnitude(direction * speed - planar,
                acceleration * Time.fixedDeltaTime * Mathf.Clamp01(input.magnitude));
            if (delta.sqrMagnitude > 0.000001f)
                stateMachine.Player.Motor.Execute(MotionCommand.ChangeVelocity(delta));
        }

        protected virtual void ResetSprintState()
        {
            stateMachine.ReusableData.ShouldSprint = false;
        }

    }
}
