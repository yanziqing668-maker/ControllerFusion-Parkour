namespace ControllerFusion
{
    using UnityEngine;

    public enum MotionPose
    {
        Other, Rising, Sliding, Dashing, Falling, HardStopping, Idling, Jumping, LightLanding, LightStopping, MediumStopping, Rolling, Running, Sprinting, Vault, Walking, HardLanding,
        WallRunning, Gripping, Hanging, LowClimbing, HighClimbing, Grappling
    }

    public enum CarryAction { None, Vault, Roll }

    // Read-only presentation data. Only the movement state machine selects a successor.
    public readonly struct TraversalFlow
    {
        public readonly MotionPose Pose;
        public readonly CarryAction Action;
        public readonly float EntrySpeed;
        public readonly bool Moving, SprintHeld;
        internal TraversalFlow(MotionPose pose, CarryAction action, float speed, bool moving, bool sprint)
        {
            Pose = pose;
            Action = action;
            EntrySpeed = speed;
            Moving = moving;
            SprintHeld = sprint;
        }
        public float Intensity => Mathf.InverseLerp(4.5f, 9.5f, EntrySpeed);
    }

    public class PlayerMovementStateMachine : StateMachine
    {
        public ControllerFusionPlayer Player { get; }
        public PlayerStateReusableData ReusableData { get; }
        public bool SupportsFootIK => currentState is PlayerIdlingState || currentState is PlayerMovingState ||
            currentState is PlayerStoppingState || currentState is PlayerLightLandingState ||
            currentState is PlayerHardLandingState;
        public PlayerIdlingState IdelingState { get; }
        public PlayerDashingState DashingState { get; }
        public PlayerWalkingState WalkingState { get; }
        public PlayerRunningState RunningState { get; }
        public PlayerSprintingState SprintingState { get; }

        public PlayerLightStoppingState LightStoppingState { get; }
        public PlayerMediumStoppingState MediumStoppingState { get; }
        public PlayerHardStoppingState HardStoppingState { get; }

        public PlayerJumpingState JumpingState { get; }
        public PlayerFallingState FallingState { get; }

        public PlayerLightLandingState LightLandingState { get; }
        public PlayerHardLandingState HardLandingState { get; }
        public PlayerRollingState RollingState { get; }
        public PlayerLowClimbingState LowClimbingState { get; }
        public PlayerHighClimbingState HighClimbingState { get; }
        private PlayerVaultState vaultState;
        internal PlayerGrapplingState Grapple { get; }
        private readonly BarSwingState swing;
        internal BarSwingState Pole => currentState == swing && swing != null && swing.Vertical ? swing : null;
        internal GripTimeline.Snapshot GripFrame => swing?.GripFrame ?? default;
        internal GripTimeline.Pose GripPose => swing?.DisplayPose ?? default;
        internal float GripAge => swing?.PoseAge ?? 0;
        internal void AdvanceGripTail()
        {
            if (currentState != swing) swing?.AdvanceTail(currentState == FallingState);
        }
        internal float PolePhase => currentState == swing && swing != null ? swing.PolePhase : 0;
        internal bool ShortSwingLink => currentState == swing && swing != null && swing.ShortLink;
        internal Vector3? SwingDestination => currentState == swing ? swing?.Destination : null;
        internal float? SwingPhase => currentState == swing && swing != null && swing.Swinging ? swing.Phase : (float?)null;
        internal Vector3? Grip => (currentState as BarSwingState)?.Anchor;
        internal bool TrySwing() => IsAirborne && (WallAnimation == 0 || JumpingState.AimingForBar) && swing != null && swing.TryCatch();
        internal PlayerHangingState HangingState { get; private set; }
        internal PlayerHangingState ActiveHang => currentState as PlayerHangingState;
        internal bool IsAirborne => currentState is PlayerJumpingState || currentState is PlayerFallingState;
        internal PlayerClimbingState ActiveClimb => currentState as PlayerClimbingState;
        internal LowClimbFailure LastClimbFailure { get; private set; }

        private readonly LowClimbProbe climbProbe;
        private readonly WallTraversalController wallTraversal;
        internal IState CurrentState => currentState;
        internal int WallAnimation => wallTraversal.WallAnimation;
        internal Vector3 WallMoveDirection => wallTraversal.MoveDirection;
        internal void ClearWallJump() => wallTraversal.ClearWallJump();
        internal void QueueWallJump() => wallTraversal.QueueWallJump();
        internal void UpdateWallTraversal() => wallTraversal.UpdateWallTraversal();
        internal void AllowKickAfterFinishedRun(WallContact contact) => wallTraversal.AllowKickAfterFinishedRun(contact);
        internal bool TryWallKick(WallContact contact) => wallTraversal.TryWallKick(contact);
        internal bool HasWallLandingSupport() => wallTraversal.HasWallLandingSupport();

        // Instantaneous state for feedback that must run before the next motion frame.
        internal MotionPose CurrentPose => currentState switch
        {
            PlayerHangingState _ => MotionPose.Hanging,
            PlayerWallRunningState _ => MotionPose.WallRunning,
            BarSwingState _ => MotionPose.Gripping,
            PlayerGrapplingState _ => MotionPose.Grappling,
            PlayerLowClimbingState _ => MotionPose.LowClimbing,
            PlayerHighClimbingState _ => MotionPose.HighClimbing,
            SlideState _ => MotionPose.Sliding,
            PlayerDashingState _ => MotionPose.Dashing,
            PlayerFallingState _ => MotionPose.Falling,
            PlayerHardLandingState _ => MotionPose.HardLanding,
            PlayerHardStoppingState _ => MotionPose.HardStopping,
            PlayerIdlingState _ => MotionPose.Idling,
            PlayerJumpingState _ => MotionPose.Jumping,
            PlayerLightLandingState _ => MotionPose.LightLanding,
            PlayerLightStoppingState _ => MotionPose.LightStopping,
            PlayerMediumStoppingState _ => MotionPose.MediumStopping,
            PlayerRollingState _ => MotionPose.Rolling,
            PlayerRunningState _ => MotionPose.Running,
            PlayerSprintingState _ => MotionPose.Sprinting,
            PlayerVaultState _ => MotionPose.Vault,
            PlayerWalkingState _ => MotionPose.Walking,
            _ => MotionPose.Other
        };

        private SlideState slide;
        internal bool StartSlide()
        {
            if (slide == null || !(currentState is PlayerMovingState) || Player.Motion.PlanarSpeed < 4 ||
                ReusableData.MovementInput == Vector2.zero || !climbProbe.HasCloseSupport(Player.Motion.Position)) return false;
            ChangeState(slide);
            return true;
        }

        private float jumpUntil = float.NegativeInfinity;
        internal void ClearCarryJump() => jumpUntil = float.NegativeInfinity;
        internal void BufferCarryJump()
        {
            if ((currentState is SlideState || currentState is PlayerVaultState || currentState is PlayerRollingState) &&
                Player.Control.Allows(FusionAbility.Jump))
                jumpUntil = Time.time + Mathf.Clamp(Player.Momentum.carryJumpWindow, 0, .4f);
        }

        private float carrySpeed;
        internal TraversalFlow Flow
        {
            get
            {
                var action = currentState is PlayerVaultState ? CarryAction.Vault :
                    currentState is PlayerRollingState ? CarryAction.Roll : CarryAction.None;
                // Preserve the existing frame/score contract, including its action sequence numbers.
                var pose = CurrentPose switch
                {
                    MotionPose.Hanging when currentState is PlayerHangingState h && h.Stage == HangPhase.Rise => MotionPose.Rising,
                    MotionPose.Hanging or MotionPose.WallRunning or MotionPose.Gripping or
                        MotionPose.LowClimbing or MotionPose.HighClimbing => MotionPose.Other,
                    var value => value
                };
                return new TraversalFlow(pose, action, action == CarryAction.None ? 0 : carrySpeed,
                    ReusableData.MovementInput != Vector2.zero, Player.Input.SprintHeld);
            }
        }

        internal void CaptureCarry()
        {
            ClearCarryJump();
            carrySpeed = Player.Motion.PlanarSpeed;
        }

        internal bool ResumeStride()
        {
            var flow = Flow;
            bool jump = Time.time <= jumpUntil && Player.Control.Allows(FusionAbility.Jump);
            ClearCarryJump();
            if (!flow.Moving)
            {
                ChangeState(flow.Action == CarryAction.Roll ? (IState)MediumStoppingState : IdelingState);
                return false;
            }
            if (flow.SprintHeld) ChangeState(SprintingState);
            else if (ReusableData.ShouldWalk) ChangeState(WalkingState);
            else ChangeState(RunningState);
            return jump;
        }

        internal void RecordClimbFailure(LowClimbFailure failure) => LastClimbFailure = failure;

        // The preference survives traversal. Only ordinary locomotion can switch gait immediately.
        internal void ToggleWalk()
        {
            ReusableData.ShouldWalk = !ReusableData.ShouldWalk;
            if (currentState == RunningState && ReusableData.ShouldWalk)
                ChangeState(WalkingState);
            else if (currentState == WalkingState && !ReusableData.ShouldWalk)
                ChangeState(RunningState);
        }

        internal bool HasCarryJump => Time.time <= jumpUntil && Player.Control.Allows(FusionAbility.Jump);

        internal bool TrySideRise(WallContact contact)
        {
            if (climbProbe == null || !Player.Input.SprintHeld || !Player.Control.Allows(FusionAbility.Hang))
                return false;
            var motion = Player.Motion;
            var facing = Quaternion.LookRotation(-contact.Normal, Vector3.up);
            // Sample ahead along the same wall. The Motor still sweeps from the actual feet.
            var approach = new MotionSnapshot(motion.Position + contact.Tangent * 1.22f, motion.Velocity, facing);
            return climbProbe.TryFind(approach, out var edge, true, true, true) &&
                edge.Wall.GetComponentInParent<WallTraversalSurface>() == contact.Surface &&
                edge.Edge.y - motion.Position.y > .55f &&
                HangingState.TryStart(edge, true, contact.Tangent, contact.Surface.Runout(contact.Tangent, contact.Normal));
        }

        internal bool TryFlowObstacle()
        {
            if (climbProbe == null || !Player.Input.SprintHeld || ReusableData.MovementInput.y < .6f) return false;
            bool vault = currentState == SprintingState && Player.Control.Allows(FusionAbility.Vault);
            bool catchEdge = IsAirborne && WallAnimation == 0 && Player.Control.Allows(FusionAbility.Hang);
            if (!vault && !catchEdge) return false;
            var motion = Player.Motion;
            if (motion.LocalVelocity.z < 5f || motion.VerticalSpeed < -5f) return false;
            Vector3 forward = motion.Rotation * Vector3.forward;
            if (!Physics.Raycast(motion.Position + Vector3.up * .38f, forward, out var wall, .87f,
                Player.LayerData.GroundLayer, QueryTriggerInteraction.Ignore) ||
                Vector3.Dot(forward, -wall.normal) < .92f) return false;
            bool started;
            if (vault)
                started = climbProbe.TryFind(motion, out var sill) && sill.IsVault && vaultState.TryStart(sill);
            else
                started = climbProbe.TryFind(motion, out var ledge, true, true, true) &&
                    ledge.Edge.y - motion.Position.y > .55f && HangingState.TryStart(ledge, true);
            if (started) LastClimbFailure = LowClimbFailure.None;
            return started;
        }

        internal bool TryStartClimb()
        {
            if (climbProbe == null)
                return false;
            if (IsAirborne && Player.Control.Allows(FusionAbility.Hang) &&
                climbProbe.TryFind(Player.Motion, out LowClimbTarget ledge, true, true) &&
                HangingState.TryStart(ledge))
                return true;
            if (!climbProbe.TryFind(Player.Motion, out LowClimbTarget target, IsAirborne))
            {
                LastClimbFailure = climbProbe.LastFailure;
                return false;
            }

            var required = target.IsVault ? FusionAbility.Vault :
                target.IsHigh ? FusionAbility.HighClimb : FusionAbility.LowClimb;
            if (!Player.Control.Allows(required))
                return false;

            PlayerClimbingState climb = target.IsHigh ? (PlayerClimbingState)HighClimbingState : LowClimbingState;
            if (target.IsVault)
                climb = vaultState;
            bool started = climb.TryStart(target);
            LastClimbFailure = climb.LastFailure;
            return started;
        }

        internal bool InFreeMotion => currentState is PlayerIdlingState || currentState is PlayerMovingState ||
            currentState is PlayerStoppingState || IsAirborne;
        internal bool CanStartClimb => InFreeMotion && climbProbe != null;

        public PlayerMovementStateMachine(ControllerFusionPlayer player)
        {
            Player = player;
            ReusableData = new PlayerStateReusableData(player.Input);

            IdelingState = new PlayerIdlingState(this);
            DashingState = new PlayerDashingState(this);

            WalkingState = new PlayerWalkingState(this);
            RunningState = new PlayerRunningState(this);
            SprintingState = new PlayerSprintingState(this);

            LightStoppingState = new PlayerLightStoppingState(this);
            MediumStoppingState = new PlayerMediumStoppingState(this);
            HardStoppingState = new PlayerHardStoppingState(this);

            Grapple = new PlayerGrapplingState(this);
            JumpingState = new PlayerJumpingState(this);
            FallingState = new PlayerFallingState(this);
            wallTraversal = new WallTraversalController(this);

            LightLandingState = new PlayerLightLandingState(this);
            HardLandingState = new PlayerHardLandingState(this);
            RollingState = new PlayerRollingState(this);

            if (player.LowClimb != null)
            {
                climbProbe = new LowClimbProbe(player.GetComponent<CapsuleCollider>(), player.LowClimb);
                LowClimbingState = new PlayerLowClimbingState(this, climbProbe, player.LowClimb);
                HighClimbingState = new PlayerHighClimbingState(this, climbProbe, player.LowClimb);
                slide = new SlideState(this, climbProbe);
                swing = new BarSwingState(this, climbProbe);
                vaultState = new PlayerVaultState(this, climbProbe);
                HangingState = new PlayerHangingState(this, climbProbe);
            }
        }
    }
}
