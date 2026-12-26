namespace ControllerFusion
{
    using System.Collections;
    using System.Collections.Generic;
    using UnityEngine;

    public class PlayerLightLandingState : PlayerLandingState
    {
        public PlayerLightLandingState(PlayerMovementStateMachine playerMovementStateMachine) : base(playerMovementStateMachine)
        {
        }

        private float contactSpeed, elapsed, brakeTime;
        public override void Enter()
        {
            stateMachine.ReusableData.MovementSpeedModifier = 0f;
            base.Enter();

            stateMachine.ReusableData.CurrentJumpForce = airborneData.JumpData.StationaryForce;

            if (stateMachine.Player.GroundPreview != null)
            {
                contactSpeed = GetPlayerHorizontalVelocity().magnitude;
                // A sprint landing needs time to absorb momentum. Never accelerate
                // into a wall or change the vertical ground correction.
                float intensity = Mathf.InverseLerp(2f, 8.6f, contactSpeed);
                brakeTime = Mathf.SmoothStep(.16f, .36f, intensity);
                elapsed = 0;
                ResetVerticalVelocity();
                return;
            }
            if (stateMachine.ReusableData.MovementInput == Vector2.zero)
                ResetVelocity();
            else
                ResetVerticalVelocity();

        }

        public override void Update()
        {
            base.Update();

            if(stateMachine.ReusableData.MovementInput == Vector2.zero)
            {
                return;
            }

            // A held sprint can outlive its performed event across a jump.
            if (stateMachine.Player.Input.SprintHeld)
                stateMachine.ChangeState(stateMachine.SprintingState);
            else
                OnMove();
        }
        public override void OnAnimationTransitionEvent()
        {

            stateMachine.ChangeState(stateMachine.IdelingState);
        }
        public override void PhysicsUpdate()
        {
            base.PhysicsUpdate();

            if (stateMachine.Player.GroundPreview != null)
            {
                if (stateMachine.ReusableData.MovementInput != Vector2.zero) return;
                elapsed += Time.fixedDeltaTime;
                var velocity = GetPlayerHorizontalVelocity();
                float limit = contactSpeed * Mathf.SmoothStep(1, 0, elapsed / brakeTime);
                stateMachine.Player.Motor.Execute(MotionCommand.ChangeVelocity(
                    Vector3.ClampMagnitude(velocity, limit) - velocity));
                return;
            }
            if (stateMachine.ReusableData.MovementInput != Vector2.zero || !IsMovingHorizontally())
            {
                return;
            }

            ResetVelocity();
        }

    }
}
