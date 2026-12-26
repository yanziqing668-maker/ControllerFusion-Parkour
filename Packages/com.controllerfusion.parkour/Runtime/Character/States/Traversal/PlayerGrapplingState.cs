using UnityEngine;

namespace ControllerFusion
{
    internal sealed class PlayerGrapplingState : PlayerAirborneState
    {
        private ControllerFusionPlayer Player => stateMachine.Player;
        private GrappleSettings Settings => Player.Data.Grapple;
        private bool Active => stateMachine.CurrentState == this;
        private Vector3 Origin => Player.ColliderUtility.CapsuleColliderData.Collider.bounds.center;
        private Collider surface;
        private Vector3 localAnchor;
        private float length, elapsed, nextProbe;
        private bool groundLaunch;

        internal Vector3? Target { get; private set; }
        internal Vector3? Anchor => Active && surface ? surface.transform.TransformPoint(localAnchor) : (Vector3?)null;

        internal PlayerGrapplingState(PlayerMovementStateMachine machine) : base(machine) { }

        // A single press gets one attempt. Losing a target or landing cannot
        // silently attach to another surface while the same button is held.
        internal bool ReadInput()
        {
            var input = Player.Input;
            if (Active)
            {
                if (!input.GrappleHeld) Cancel();
                return true;
            }

            if (!input.HasGrapple || (input.GrappleHeld && !input.GrapplePressed) ||
                !Player.Control.Allows(FusionAbility.Grapple) ||
                !(stateMachine.InFreeMotion || stateMachine.CurrentState is PlayerWallRunningState ||
                  stateMachine.CurrentState == stateMachine.DashingState ||
                  stateMachine.CurrentState == stateMachine.LightLandingState))
            {
                Target = null;
                return false;
            }
            if (!input.GrapplePressed && Time.time < nextProbe) return false;
            nextProbe = Time.time + .08f;
            if (!GrappleProbe.TryFind(Origin, Player.MainCameraTransform, Player.LayerData.GroundLayer,
                Settings, out var hit))
            {
                Target = null;
                return false;
            }
            Target = hit.point;
            if (!input.GrapplePressed) return false;
            surface = hit.collider;
            localAnchor = surface.transform.InverseTransformPoint(hit.point);
            groundLaunch = stateMachine.CurrentState is PlayerGroundedState;
            stateMachine.ChangeState(this);
            return true;
        }

        public override void Enter()
        {
            base.Enter();
            StartAnimation(AnimationFlag.Fall);
            stateMachine.ClearWallJump();
            stateMachine.ClearCarryJump();
            stateMachine.ReusableData.MovementSpeedModifier = 0;
            Target = null;
            elapsed = 0;
            Vector3 delta = surface.transform.TransformPoint(localAnchor) - Origin;
            length = delta.magnitude;
            if (groundLaunch)
                Player.Motor.Execute(MotionCommand.SetVelocity(GrappleSwing.Launch(Player.Motion.Velocity, delta, Settings)));
        }

        public override void Exit()
        {
            StopAnimation(AnimationFlag.Fall);
            surface = null;
            nextProbe = 0;
            base.Exit();
        }

        internal void ResetPractice()
        {
            Target = null;
            nextProbe = 0;
            if (Active) stateMachine.ChangeState(stateMachine.IdelingState);
        }

        internal void Cancel()
        {
            Target = null;
            if (Active) stateMachine.FallingState.Launch(Player.Motion.Velocity, verifyFloor: true);
        }

        protected override void OnContactWithGround(Collider collider)
        {
            if (HasSupport()) Cancel();
        }

        public override void PhysicsUpdate()
        {
            if (!surface || !surface.enabled || !surface.gameObject.activeInHierarchy || surface.isTrigger ||
                !Player.LayerData.IsGroundLayer(surface.gameObject.layer) || HasSupport() ||
                (surface.attachedRigidbody is Rigidbody body && !body.isKinematic))
            {
                Cancel();
                return;
            }
            var motion = Player.Motion;
            var origin = Origin;
            var point = surface.transform.TransformPoint(localAnchor);
            var delta = point - origin;
            // A straight cable does not wrap around corners or pull through a ceiling.
            float dt = Time.fixedDeltaTime;
            if (delta.y <= 0 || !GrappleSwing.CanReach(delta.magnitude, length, dt, Settings) ||
                !GrappleProbe.Clear(origin, point, Player.LayerData.GroundLayer))
            {
                Cancel();
                return;
            }
            var velocity = GrappleSwing.Step(delta, motion.Velocity, Player.ViewMovement, Physics.gravity,
                elapsed, dt, Settings, ref length);
            elapsed += dt;
            Player.Motor.Execute(MotionCommand.SetVelocity(velocity));
            var planar = Vector3.ProjectOnPlane(velocity, Vector3.up);
            if (planar.sqrMagnitude > 1)
                Player.Motor.Execute(MotionCommand.RotateTo(Quaternion.RotateTowards(motion.Rotation,
                    Quaternion.LookRotation(planar), Settings.turnDegreesPerSecond * dt)));
        }
    }
}
