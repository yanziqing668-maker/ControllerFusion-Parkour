namespace ControllerFusion
{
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

        protected bool HasSupport()
        {
            var player = stateMachine.Player;
            var motion = player.Motion;
            var centre = player.ColliderUtility.CapsuleColliderData.Collider.bounds.center;
            return motion.VerticalSpeed <= 0 && Physics.Raycast(centre, Vector3.down, out var hit,
                centre.y - motion.Position.y + .08f, player.LayerData.GroundLayer, QueryTriggerInteraction.Ignore) &&
                hit.normal.y >= .6f;
        }

        // Only ordinary jumps and free fall opt in. Wall kicks keep their ballistic arc.
        protected void SteerInAir()
        {
            Vector2 input = stateMachine.ReusableData.MovementInput;
            if (input.sqrMagnitude < 0.01f) return;

            Vector3 planar = GetPlayerHorizontalVelocity();
            float speed = planar.magnitude;
            if (speed < 0.1f) return;
            Vector3 direction = stateMachine.Player.ViewMovement.normalized;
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
