using UnityEngine;

namespace ControllerFusion
{
    /// <summary>Coordinates wall acquisition, jump buffering and surface reuse between airborne states.</summary>
    internal sealed class WallTraversalController
    {
        private readonly PlayerMovementStateMachine machine;
        private ControllerFusionPlayer Player => machine.Player;
        private IState currentState => machine.CurrentState;
        private PlayerJumpingState JumpingState => machine.JumpingState;
        private PlayerFallingState FallingState => machine.FallingState;
        private PlayerStateReusableData ReusableData => machine.ReusableData;
        private bool IsAirborne => machine.IsAirborne;
        private readonly WallContactProbe wallProbe;
        private readonly PlayerWallRunningState wallRunning;
        private WallTraversalSurface lastRunSurface;
        private WallTraversalSurface lastKickSurface;
        private bool kickedSinceGrounded;
        private float wallJumpRequestUntil = float.NegativeInfinity;
        private float wallContactCooldownUntil;
        private WallContact finishedRunContact;
        private float finishedRunKickUntil;

        internal int WallAnimation => currentState == wallRunning ? wallRunning.AnimationSide :
            currentState == JumpingState ? JumpingState.WallAnimation : 0;

        internal Vector3 MoveDirection
        {
            get
            {
                Vector2 move = ReusableData.MovementInput;
                return Quaternion.Euler(0f, Player.ViewYaw, 0f) *
                    new Vector3(move.x, 0f, move.y);
            }
        }

        internal void ClearWallJump() => wallJumpRequestUntil = float.NegativeInfinity;

        internal void QueueWallJump()
        {
            if (!Player.Control.Allows(FusionAbility.WallKick)) return;
            // The grounded Jump.started callback can change state before this frame reads the edge.
            if (currentState == wallRunning || currentState == FallingState ||
                (currentState == JumpingState && JumpingState.HasLeftGround))
                wallJumpRequestUntil = Time.time + Mathf.Clamp(Player.Momentum.wallJumpWindow, 0, .4f);
        }

        internal void UpdateWallTraversal()
        {
            if (currentState is PlayerGroundedState)
            {
                lastRunSurface = null;
                lastKickSurface = null;
                kickedSinceGrounded = false;
                wallJumpRequestUntil = float.NegativeInfinity;
                wallContactCooldownUntil = 0f;
                finishedRunKickUntil = 0f;
                return;
            }

            if (!Player.Control.Allows(FusionAbility.WallKick))
                wallJumpRequestUntil = float.NegativeInfinity;
            if (!IsAirborne || Time.time < wallContactCooldownUntil)
                return;

            MotionSnapshot motion = Player.Motion;
            bool wantsKick = Time.time <= wallJumpRequestUntil;
            if (wantsKick && currentState == FallingState && finishedRunContact.Surface != null &&
                Time.time < finishedRunKickUntil && !wallProbe.HasFloor(motion, 0.08f))
            {
                // A late press at an open edge has no wall left to raycast.
                // Only a reachable, explicitly linked bar can use this grace period.
                if (finishedRunContact.Surface.KickTarget &&
                    finishedRunContact.Surface.TryLaunch(motion.Position,finishedRunContact,out _) &&
                    TryWallKick(finishedRunContact)) return;
                if (wallProbe.TryFollow(motion,finishedRunContact,out WallContact finish) &&
                    TryWallKick(finish)) return;
            }

            Vector3 input = MoveDirection;
            if (input.sqrMagnitude < 0.09f || wallProbe.HasFloor(motion, 0.22f))
                return;

            Vector3 planar = Vector3.ProjectOnPlane(motion.Velocity, Vector3.up);
            if (wantsKick && wallProbe.TryFindNearby(motion, input.normalized, lastKickSurface, out WallContact kick) &&
                TryWallKick(kick))
                return;

            if (!Player.Control.Allows(FusionAbility.WallRun)) return;

            // The jump velocity locates the arrival wall even when the player turns the camera.
            // The movement input separately decides whether to continue along that wall.
            if (lastKickSurface != null &&
                wallProbe.TryFindNearby(motion, planar.normalized, lastKickSurface, out WallContact arrival,
                    allowLowerContact: true) &&
                PlayerWallRunningState.HasRunDirection(input, arrival))
            {
                float tangentSpeed = Vector3.Dot(planar, arrival.Tangent);
                if (tangentSpeed >= 2f && Vector3.Dot(planar, arrival.Normal) <= 0.5f)
                {
                    BeginWallRun(arrival, tangentSpeed, true);
                    return;
                }
            }

            if (planar.sqrMagnitude < 9f ||
                !wallProbe.TryStartRun(motion, planar.normalized, lastRunSurface, lastKickSurface, out WallContact run) ||
                Vector3.Dot(input, run.Tangent) < 0.35f || Vector3.Dot(input, run.Normal) > 0.35f)
                return;

            BeginWallRun(run, Vector3.Dot(planar, run.Tangent));
        }

        private void BeginWallRun(WallContact contact, float speed, bool transfer = false)
        {
            lastKickSurface = null;
            lastRunSurface = contact.Surface;
            wallRunning.StartRun(contact, speed, transfer);
        }

        internal void AllowKickAfterFinishedRun(WallContact contact)
        {
            finishedRunContact = contact;
            finishedRunKickUntil = Time.time + 0.16f;
        }

        internal bool TryWallKick(WallContact contact)
        {
            if (!Player.Control.Allows(FusionAbility.WallKick) ||
                Time.time > wallJumpRequestUntil || contact.Surface == lastKickSurface)
                return false;

            wallJumpRequestUntil = float.NegativeInfinity;
            wallContactCooldownUntil = Time.time + 0.16f;
            finishedRunKickUntil = 0f;
            lastKickSurface = contact.Surface;
            JumpingState.StartWallJump(contact, kickedSinceGrounded);
            kickedSinceGrounded = true;
            return true;
        }

        internal bool HasWallLandingSupport() => wallProbe.HasFloor(Player.Motion, 0.14f);

        internal WallTraversalController(PlayerMovementStateMachine machine)
        {
            this.machine = machine;
            wallProbe = new WallContactProbe(Player.GetComponent<CapsuleCollider>(), Player.LayerData.GroundLayer);
            wallRunning = new PlayerWallRunningState(machine, wallProbe);
        }

    }
}
