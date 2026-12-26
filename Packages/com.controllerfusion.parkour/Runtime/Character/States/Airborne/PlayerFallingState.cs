namespace ControllerFusion
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using UnityEngine;

    public class PlayerFallingState : PlayerAirborneState
    {

        private PlayerFallData fallData;

        private Vector3 playerPositionOnEnter;
        private Vector3 runout;
        private bool poleFlight;
        private Vector3 transferHeading;
        private float transferRemaining, crossingRemaining;
        internal void CarryCrossing(float remaining) => crossingRemaining = remaining;

        internal void BeginBarTransfer(Vector3 velocity)
        {
            transferHeading=Vector3.ProjectOnPlane(velocity,Vector3.up).normalized;
            transferRemaining=.9f;
        }

        // Straight-ahead input means follow the launch solved from the actual release
        // pose. Deliberate lateral input or turning the view gives control back at once.
        private bool CarryBarTransfer()
        {
            if (transferRemaining<=0) return false;
            Vector2 move=stateMachine.ReusableData.MovementInput;
            Vector3 view=Quaternion.Euler(0,stateMachine.Player.ViewYaw,0)*Vector3.forward;
            if (Mathf.Abs(move.x)>.18f || move.y<-.1f || Vector3.Dot(view,transferHeading)<.92f)
            {
                transferRemaining=0;
                return false;
            }
            transferRemaining-=Time.fixedDeltaTime;
            return true;
        }
        internal void BeginPoleFlight() => poleFlight = true;

        internal void BeginRunout(Vector3 tangent) => runout = tangent;

        private bool StillDriving()
        {
            return stateMachine.Player.Input.SprintHeld &&
                Vector3.Dot(stateMachine.WallMoveDirection, runout) > .7f &&
                Vector3.Dot(stateMachine.Player.Motion.Velocity, runout) >= 5f;
        }
        public PlayerFallingState(PlayerMovementStateMachine playerMovementStateMachine) : base(playerMovementStateMachine)
        {
            fallData = airborneData.FallData;
        }

        public override void Enter()
        {
            crossingRemaining=0;
            transferRemaining=0;
            poleFlight = false;
            runout = Vector3.zero;
            base.Enter();

            StartAnimation(AnimationFlag.Fall);

            playerPositionOnEnter = stateMachine.Player.transform.position;

            stateMachine.ReusableData.MovementSpeedModifier = 0f;

            ResetVerticalVelocity();
        }

        public override void Exit()
        {
            base.Exit();

            StopAnimation(AnimationFlag.Fall);
        }

        public override void PhysicsUpdate()
        {
            base.PhysicsUpdate();

            if (runout != Vector3.zero && !StillDriving()) runout = Vector3.zero;
            var move = stateMachine.ReusableData.MovementInput;
            if (Mathf.Abs(move.x) > .18f || move.y < -.1f) crossingRemaining = 0;
            if (crossingRemaining > 0) crossingRemaining -= Time.fixedDeltaTime;
            else if (!CarryBarTransfer()) SteerInAir();
            LimitVerticalVelocity();
        }

        protected override void ResetSprintState()
        {

        }

        protected override void OnContactWithGround(Collider collider)

        {
            float fallDistance = playerPositionOnEnter.y - stateMachine.Player.transform.position.y;

            if (poleFlight && fallDistance > .4f && fallDistance < 4f &&
                stateMachine.Player.Motion.PlanarSpeed > 6 && stateMachine.Player.Motion.VerticalSpeed < -2)
            {
                // Keep a held run flowing into a stepping landing. Neutral or sprint rolls through.
                if (stateMachine.Player.Input.Movement.y > .5f && !stateMachine.Player.Input.SprintHeld)
                    stateMachine.ChangeState(stateMachine.LightLandingState);
                else stateMachine.ChangeState(stateMachine.RollingState);
                return;
            }
            if(fallDistance < fallData.MinimumDistanceToBeConsideredHardFall)
            {
                // Only a committed wall exit can roll off a shallow drop.
                if (runout != Vector3.zero && fallDistance >= .35f && StillDriving())
                    stateMachine.ChangeState(stateMachine.RollingState);
                else
                    stateMachine.ChangeState(stateMachine.LightLandingState);

                return;
            }

            if (stateMachine.ReusableData.ShouldWalk && !stateMachine.ReusableData.ShouldSprint || stateMachine.ReusableData.MovementInput == Vector2.zero)
            {
                stateMachine.ChangeState(stateMachine.HardLandingState);
                return;
            }
            stateMachine.ChangeState(stateMachine.RollingState);
        }

        private void LimitVerticalVelocity()
        {
            Vector3 playerVerticalVelocity = GetPlayerVerticalVelocity();

            if(playerVerticalVelocity.y >= -fallData.FallSpeedLimit)
            {
                return;
            }

            Vector3 limitedVelocity = new Vector3(0f, -fallData.FallSpeedLimit - playerVerticalVelocity.y, 0f);

            stateMachine.Player.Motor.Execute(MotionCommand.ChangeVelocity(limitedVelocity));

        }

    }
}
