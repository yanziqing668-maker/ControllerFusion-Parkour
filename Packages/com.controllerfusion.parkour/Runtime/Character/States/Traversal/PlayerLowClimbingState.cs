using UnityEngine;

namespace ControllerFusion
{
    public abstract class PlayerClimbingState : IState
    {
        private readonly PlayerMovementStateMachine stateMachine;
        private readonly float exitTime;
        private readonly float timeout;
        private float elapsed;
        private readonly LowClimbProbe probe;
        internal Vector3 Anchor => target.HandAnchor;
        internal float Progress => progress;
        internal float Lift => appliedLift;
        private LowClimbTarget target;
        private Vector3 pendingPosition;
        private Quaternion pendingRotation;
        private float progress;
        private float lift, appliedLift;
        private bool hasRootMotion;
        private bool landingSubmitted;
        private bool active;

        internal LowClimbFailure LastFailure { get; private set; }

        protected PlayerClimbingState(PlayerMovementStateMachine stateMachine, LowClimbProbe probe,
            float exitTime, float timeout)
        {
            this.stateMachine = stateMachine;
            this.probe = probe;
            this.exitTime = exitTime;
            this.timeout = timeout;
        }

        internal bool TryStart(LowClimbTarget candidate)
        {
            target = candidate;
            if (target.IsVault) stateMachine.CaptureCarry();
            if (!stateMachine.Player.Motor.BeginPoseControl())
            {
                LastFailure = LowClimbFailure.PoseControlUnavailable;
                return false;
            }

            LastFailure = LowClimbFailure.None;
            stateMachine.ChangeState(this);
            return true;
        }

        public void Enter()
        {
            elapsed = 0f;
            pendingPosition = Vector3.zero;
            pendingRotation = Quaternion.identity;
            progress = 0f;
            appliedLift = lift = 0;
            if (target.IsVault && stateMachine.Player.GroundPreview != null)
            {
                // Measured on the one-hand vault at phase .37. Never lower the
                // body into a shorter obstacle. Existing IK handles residuals.
                lift = Mathf.Clamp(target.HandAnchor.y - stateMachine.Player.Motion.Position.y - .91f, 0, .065f);
            }
            hasRootMotion = false;
            landingSubmitted = false;
            active = true;
            if (target.IsVault)
                probe.SetVaultPosture(true);
        }

        public void Exit()
        {
            active = false;
            if (target.IsVault)
                probe.SetVaultPosture(false);
            stateMachine.Player.Motor.EndPoseControl();
        }

        public void HandleInput()
        {
        }

        public void Update()
        {
        }

        public void PhysicsUpdate()
        {
            MotionSnapshot current = stateMachine.Player.Motion;
            if (landingSubmitted)
            {
                bool supported = probe.IsStandingValid(target, current.Position, current.Rotation);
                if (!supported)
                    LastFailure = LowClimbFailure.NoLandingSupport;
                Finish(supported);
                return;
            }

            if (!target.Wall || !target.Wall.enabled || !target.Support || !target.Support.enabled)
            {
                Finish(probe.HasCloseSupport(current.Position));
                return;
            }

            elapsed += Time.fixedDeltaTime;
            if (elapsed >= timeout)
            {
                LastFailure = LowClimbFailure.AnimationTimeout;
                Finish(probe.HasCloseSupport(current.Position));
                return;
            }

            if (!hasRootMotion)
                return;

            Vector3 next = current.Position + pendingPosition;
            Quaternion rotation = current.Rotation * pendingRotation;
            pendingPosition = Vector3.zero;
            pendingRotation = Quaternion.identity;
            hasRootMotion = false;

            if (target.IsVault)
            {
                if (lift > 0)
                {
                    float desired = lift * VaultLift.Weight(progress);
                    next.y += desired - appliedLift;
                    appliedLift = desired;
                }
                // MatchTarget can undershoot the floor on a fast final sample.
                // Correct only the descent, before the existing swept clearance test.
                float settle = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.81f, .93f, progress));
                if (next.y < target.Standing.y)
                    next.y = Mathf.Lerp(next.y, target.Standing.y, settle);
                next = probe.LimitVaultApproach(current.Position, next, target);
            }
            if (!probe.CanMoveTraversal(current.Position, next, rotation, target, target.IsVault))
            {
                LastFailure = LowClimbFailure.BlockedPath;
                Finish(probe.HasCloseSupport(current.Position));
                return;
            }

            stateMachine.Player.Motor.Execute(MotionCommand.MovePose(next, rotation));
            landingSubmitted = progress >= exitTime;
        }

        public void OnAnimationEnterEvent()
        {
        }

        public void OnAnimationExitEvent()
        {
        }

        public void OnAnimationTransitionEvent()
        {
        }

        public void OnTriggerEnter(Collider collider)
        {
        }

        public void OnTriggerExit(Collider collider)
        {
        }

        internal bool TryGetPresentation(out LowClimbTarget climbTarget)
        {
            climbTarget = target;
            return active;
        }

        internal void QueueRootMotion(Vector3 deltaPosition, Quaternion deltaRotation, float normalizedTime)
        {
            if (!active || landingSubmitted)
                return;

            pendingPosition += deltaPosition;
            pendingRotation *= deltaRotation;
            progress = normalizedTime;
            hasRootMotion = true;
        }

        private void Finish(bool supported)
        {
            stateMachine.RecordClimbFailure(LastFailure);
            if (supported && target.IsVault && landingSubmitted && LastFailure == LowClimbFailure.None)
            {
                var flow = stateMachine.Flow;
                bool jump = stateMachine.ResumeStride(); // Exit restores the dynamic body before applying velocity.
                if (flow.Moving && flow.EntrySpeed > 0)
                {
                    Vector2 stick = stateMachine.ReusableData.MovementInput;
                    Vector3 desired = Quaternion.Euler(0, stateMachine.Player.ViewYaw, 0) *
                        new Vector3(stick.x, 0, stick.y);
                    Vector3 forward = target.Facing * Vector3.forward;
                    float carry = Mathf.Clamp01(Vector3.Dot(desired, forward));
                    stateMachine.Player.Motor.Execute(MotionCommand.SetVelocity(
                        forward * stateMachine.Player.Momentum.Vault(flow.EntrySpeed, carry, flow.SprintHeld, stateMachine.ReusableData.ShouldWalk)));
                }
                if (jump) stateMachine.ChangeState(stateMachine.JumpingState);
            }
            else if (supported)
                stateMachine.ChangeState(stateMachine.IdelingState);
            else
                stateMachine.ChangeState(stateMachine.FallingState);
        }
    }

    public sealed class PlayerLowClimbingState : PlayerClimbingState
    {
        internal PlayerLowClimbingState(PlayerMovementStateMachine machine, LowClimbProbe probe,
            LowClimbProfile profile) : base(machine, probe, profile.LowExitTime, profile.LowTimeout)
        {
        }
    }

    public sealed class PlayerHighClimbingState : PlayerClimbingState
    {
        internal PlayerHighClimbingState(PlayerMovementStateMachine machine, LowClimbProbe probe,
            LowClimbProfile profile) : base(machine, probe, profile.HighExitTime, profile.HighTimeout)
        {
        }
    }
    // A low passage keeps the compact shape until there is space to stand.
    internal sealed class SlideState : IState
    {
        private readonly PlayerMovementStateMachine machine;
        private readonly LowClimbProbe probe;
        private Vector3 forward;
        private float speed, age;
        internal SlideState(PlayerMovementStateMachine machine, LowClimbProbe probe)
        {
            this.machine = machine;
            this.probe = probe;
        }
        public void Enter()
        {
            machine.CaptureCarry();
            var motion = machine.Player.Motion;
            forward = Vector3.ProjectOnPlane(motion.Velocity, Vector3.up).normalized;
            speed = motion.PlanarSpeed;
            age = 0;
            probe.BeginSlide();
        }
        public void PhysicsUpdate()
        {
            age += Time.fixedDeltaTime;
            var player = machine.Player;
            var motion = player.Motion;
            bool clear = probe.IsPoseClear(motion.Position, motion.Rotation);
            bool support = Physics.Raycast(motion.Position + Vector3.up * .35f, Vector3.down, out var floor,
                .65f, player.LayerData.GroundLayer, QueryTriggerInteraction.Ignore);
            if (clear && !support)
            {
                machine.ChangeState(machine.FallingState);
                return;
            }
            if (clear && (age >= player.Momentum.SlideDuration || (age >= .28f && machine.HasCarryJump)))
            {
                if (machine.ReusableData.MovementInput == Vector2.zero)
                    machine.ChangeState(machine.MediumStoppingState);
                else if (machine.ResumeStride()) machine.ChangeState(machine.JumpingState);
                return;
            }
            float drive = player.Momentum.Slide(speed, age);
            Vector3 desired = forward * drive;
            if (age >= player.Momentum.SlideDuration)
            {
                var input = machine.ReusableData.MovementInput;
                desired = Quaternion.Euler(0, player.ViewYaw, 0) * new Vector3(input.x, 0, input.y) * 4f;
            }
            desired.y = support ? Mathf.Clamp((floor.point.y - motion.Position.y) * 22f, -3, 3) : motion.VerticalSpeed;
            player.Motor.Execute(MotionCommand.ChangeVelocity(desired - motion.Velocity));
        }
        public void Exit() => probe.SetVaultPosture(false);
        public void HandleInput() {}
        public void Update() {}
        public void OnAnimationEnterEvent() {}
        public void OnAnimationExitEvent() {}
        public void OnAnimationTransitionEvent() {}
        public void OnTriggerEnter(Collider collider) {}
        public void OnTriggerExit(Collider collider) {}
    }

    public sealed class PlayerVaultState : PlayerClimbingState
    {
        internal PlayerVaultState(PlayerMovementStateMachine machine, LowClimbProbe probe)
            : base(machine, probe, 0.94f, 1.55f)
        {
        }
    }
}
