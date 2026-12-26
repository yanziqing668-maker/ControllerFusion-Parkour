using UnityEngine;

namespace ControllerFusion
{
    internal enum HangPhase { None, Catch, Idle, Left, Right, Drop, Backflip, PullUp, Rise }

    public sealed class PlayerHangingState : IState
    {
        private readonly PlayerMovementStateMachine machine;
        private readonly LowClimbProbe probe;
        private LowClimbTarget target;
        private LowClimbTarget previousGrip;
        private Quaternion startRotation;
        private Vector3 cornerWaypoint;
        private bool aroundCorner;
        private bool reachedCorner;
        private Vector3 destination;
        private Vector3 start;
        private float progress;
        private float elapsed;
        private Vector3 pending;
        private bool lateralLatched;
        public int PhaseVersion { get; private set; }
        public bool IdleReady { get; set; }
        public float Progress => progress;
        public Vector3 HandTarget(float lateral)
        {
            Vector3 end = probe.HandOnEdge(target, lateral);
            if (Stage != HangPhase.Left && Stage != HangPhase.Right)
                return end;

            bool leading = (Stage == HangPhase.Left) == (lateral < 0f);
            float t = leading ? Mathf.InverseLerp(0.14f, 0.48f, progress) :
                Mathf.InverseLerp(0.48f, 0.78f, progress);
            return Vector3.Lerp(probe.HandOnEdge(previousGrip, lateral), end, Mathf.SmoothStep(0f, 1f, t));
        }
        public Vector3 Edge => target.Edge;
        public Vector3 WallNormal => target.WallNormal;
        public float RiseDuration { get; private set; }
        private float exitSpeed;
        internal bool FastCatch { get; private set; }
        internal HangPhase Stage { get; private set; }
        // Keep the diagnostic API without making state transitions depend on strings.
        private static readonly string[] PhaseNames = System.Enum.GetNames(typeof(HangPhase));
        public string Phase => Stage == HangPhase.None ? null : PhaseNames[(int)Stage];

        internal PlayerHangingState(PlayerMovementStateMachine machine, LowClimbProbe probe)
        {
            this.machine = machine;
            this.probe = probe;
        }

        private Vector3 carryAlong, runoutOffset;
        internal bool TryStart(LowClimbTarget candidate, bool automatic = false, Vector3 along = default, Vector3 runout = default)
        {
            var entry = machine.Player.Motion;
            Vector3 position = probe.HangPosition(candidate);
            if (!probe.CanMoveTraversal(machine.Player.Motion.Position, position, candidate.Facing, candidate) ||
                !machine.Player.Motor.BeginPoseControl())
                return false;
            FastCatch = entry.PlanarSpeed > 5f && machine.Player.Input.SprintHeld;
            target = candidate;
            machine.ChangeState(this);
            lateralLatched = false;
            RiseDuration = Mathf.Lerp(.67f, .84f, Mathf.InverseLerp(1f, 2.12f, candidate.Standing.y - entry.Position.y))
                + (along == Vector3.zero ? 0 : .07f);
            carryAlong = along;
            exitSpeed = machine.Player.Momentum.Mantle(along == Vector3.zero
                ? Vector3.Dot(entry.Velocity, candidate.Facing * Vector3.forward) : entry.PlanarSpeed);
            runoutOffset = Vector3.zero;
            if (automatic && runout != Vector3.zero)
            {
                // A quadratic push over the final 45% reaches the requested exit speed.
                float dt = Time.fixedDeltaTime;
                float aligned = Mathf.Round(RiseDuration / dt) * dt;
                Vector3 push = runout * (.5f * .45f * aligned * exitSpeed);
                if (probe.IsStandingValid(candidate, candidate.Standing + push, Quaternion.LookRotation(runout)))
                {
                    // Avoid a fractional last step that brakes just before velocity handoff.
                    RiseDuration = aligned;
                    runoutOffset = push;
                    carryAlong = runout;
                }
            }
            Begin(automatic ? HangPhase.Rise : HangPhase.Catch, automatic ? candidate.Standing : position);
            return true;
        }

        private void Begin(HangPhase phase, Vector3 end)
        {
            Stage = phase;
            PhaseVersion++;
            IdleReady = false;
            start = machine.Player.Motion.Position;
            startRotation = machine.Player.Motion.Rotation;
            destination = end;
            progress = elapsed = 0f;
            pending = Vector3.zero;
        }

        public void Enter() {}
        public void Exit() => machine.Player.Motor.EndPoseControl();
        public void HandleInput() {}
        public void Update()
        {
            var input = machine.Player.Input;
            Vector2 move = input.Movement;
            if (Mathf.Abs(move.x) < 0.3f)
                lateralLatched = false;
            if (Stage != HangPhase.Idle || !IdleReady)
                return;

            if (input.JumpPressed && input.Control.Allows(FusionAbility.Jump))
                Begin(HangPhase.Backflip, start);
            else if (move.y < -0.5f)
                Begin(HangPhase.Drop, start);
            else if (move.y > 0.5f && probe.IsStandingValid(target, target.Standing, target.Facing))
                Begin(HangPhase.PullUp, target.Standing);
            else if (!lateralLatched && Mathf.Abs(move.x) > 0.5f)
            {
                lateralLatched = true;
                if (TryNextGrip(machine.Player.Motion.Position, Mathf.Sign(move.x), out LowClimbTarget next))
                {
                    previousGrip = target;
                    target = next;
                    Begin(move.x < 0f ? HangPhase.Left : HangPhase.Right, probe.HangPosition(next));
                }
            }
        }

        private bool TryNextGrip(Vector3 from, float direction, out LowClimbTarget next)
        {
            aroundCorner = false;
            Vector3 side = target.Facing * Vector3.right * direction;
            Vector3 raised = from + Vector3.up * 0.35f;
            Vector3 shifted = raised + side * 0.45f;
            if (TryAdjacentGrip(from, shifted, target.Facing, direction, out next))
                return true;

            if (probe.TryFindHangCorner(target, from, side, out next, out cornerWaypoint))
            {
                aroundCorner = true;
                reachedCorner = false;
                return true;
            }

            // Follow curved sections and allow a shorter step when a regular hop overshoots an end.
            for (int angle = 30; angle <= 60; angle += 30)
            {
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Quaternion facing = Quaternion.AngleAxis(angle * sign, Vector3.up) * target.Facing;
                    if (TryAdjacentGrip(from, shifted, facing, direction, out next))
                        return true;
                }
            }
            return TryAdjacentGrip(from, raised + side * 0.23f, target.Facing, direction, out next);
        }

        private bool TryAdjacentGrip(Vector3 from, Vector3 origin, Quaternion facing, float direction,
            out LowClimbTarget next)
        {
            return probe.TryFind(new MotionSnapshot(origin, Vector3.zero, facing), out next, true, true) &&
                IsAdjacent(next, direction) && Mathf.Abs(next.Edge.y - target.Edge.y) < 0.20f &&
                probe.CanMoveTraversal(from, probe.HangPosition(next), next.Facing, next);
        }

        private bool IsAdjacent(LowClimbTarget next, float direction)
        {
            Vector3 delta = next.Edge - target.Edge;
            Vector3 lateral = target.Facing * Vector3.right * direction;
            return Vector3.Dot(delta, lateral) >= 0.12f && delta.sqrMagnitude <= 0.72f * 0.72f &&
                Vector3.Dot(next.WallNormal, target.WallNormal) > 0.3f;
        }

        public void Sample(Vector3 delta, float time)
        {
            pending += delta;
            progress = Mathf.Max(progress, time);
        }

        public void PhysicsUpdate()
        {
            if (Stage == HangPhase.None)
                return;
            var player = machine.Player;
            var motion = player.Motion;
            if (Stage == HangPhase.Idle)
            {
                if (!target.Wall || !target.Wall.enabled)
                    machine.ChangeState(machine.FallingState);
                return;
            }
            elapsed += Time.fixedDeltaTime;
            if (!target.Wall || elapsed > 2.6f)
            {
                machine.ChangeState(machine.FallingState);
                return;
            }
            if (Stage == HangPhase.Rise)
            {
                if (!player.Control.Allows(FusionAbility.Hang) || !target.Wall.enabled ||
                    !target.Support || !target.Support.enabled)
                {
                    machine.ChangeState(machine.FallingState);
                    return;
                }
                // Check the actual Motor pose after the final fixed step.
                if (progress >= 1f)
                {
                    if (!probe.IsStandingValid(target, motion.Position, motion.Rotation))
                    {
                        machine.ChangeState(machine.FallingState);
                        return;
                    }
                    machine.ResumeStride();
                    if (player.Input.SprintHeld && machine.ReusableData.MovementInput.y > .5f)
                        player.Motor.Execute(MotionCommand.SetVelocity((carryAlong == Vector3.zero
                            ? target.Facing * Vector3.forward : carryAlong) * exitSpeed));
                    return;
                }
                progress = elapsed + 1e-6f >= RiseDuration ? 1f : elapsed / RiseDuration;
                float t = progress;
                // Stay outside the lip until the lower capsule clears it, then drive across.
                var outside = probe.HangPosition(target);
                var step = Vector3.Lerp(start, outside, 1 - Mathf.Pow(1 - Mathf.Clamp01(t / .58f), 2));
                float over = Mathf.InverseLerp(.55f, 1f, t);
                // Ease across the lip without pulling the capsule into the wall early.
                float across = runoutOffset == Vector3.zero ? over * over * (1.5f - .5f * over)
                    : Mathf.SmoothStep(0, 1, over);
                step = Vector3.Lerp(step, destination, across);
                step += runoutOffset * (over * over);
                float lift = Mathf.Clamp01(t / .86f);
                step.y = Mathf.Lerp(start.y, destination.y, lift * (1.65f - .65f * lift))
                    + .08f * Mathf.Sin(Mathf.PI * t);
                if (!probe.CanMoveTraversal(motion.Position, step, target.Facing, default))
                {
                    machine.ChangeState(machine.FallingState);
                    return;
                }
                var riseRotation = target.Facing;
                if (carryAlong != Vector3.zero)
                {
                    riseRotation = Quaternion.Slerp(startRotation, riseRotation, Mathf.SmoothStep(0, 1, t / .32f));
                    riseRotation = Quaternion.Slerp(riseRotation, Quaternion.LookRotation(carryAlong),
                        Mathf.SmoothStep(0, 1, (t - .65f) / .35f));
                }
                player.Motor.Execute(MotionCommand.MovePose(step, riseRotation));
                return;
            }
            bool release = Stage == HangPhase.Drop || Stage == HangPhase.Backflip;
            if (Stage == HangPhase.Backflip)
            {
                float inward = Vector3.Dot(pending, target.WallNormal);
                if (inward < 0f)
                    pending -= 2f * inward * target.WallNormal;
                Vector3 horizontal = Vector3.ProjectOnPlane(pending, Vector3.up);
                pending -= horizontal / 3f;
            }
            Vector3 next = release ? motion.Position + pending :
                Vector3.Lerp(start, destination, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress / 0.94f)));
            bool cornerHop = aroundCorner && (Stage == HangPhase.Left || Stage == HangPhase.Right);
            if (cornerHop)
            {
                float t = Mathf.Clamp01(progress / 0.94f);
                // Animation can advance faster than the capped root motion. Finish the outside leg first.
                if (Vector3.Distance(motion.Position, cornerWaypoint) < 0.015f)
                    reachedCorner = true;
                next = reachedCorner
                    ? Vector3.Lerp(cornerWaypoint, destination, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 2f - 1f)))
                    : Vector3.Lerp(start, cornerWaypoint, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 2f)));
            }
            if (Stage == HangPhase.Left || Stage == HangPhase.Right)
                next = Vector3.MoveTowards(motion.Position, next, 1.5f * Time.fixedDeltaTime);
            if (Stage == HangPhase.PullUp)
            {
                float lift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.73f, progress));
                float inward = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.49f, 0.99f, progress));
                next = Vector3.Lerp(start, destination, inward);
                next.y = Mathf.Lerp(start.y, destination.y, lift);
            }
            bool dropLanded = false;
            if (Stage == HangPhase.Drop && probe.TryDropLanding(next, target.Facing, out Vector3 standing))
            {
                next = standing;
                dropLanded = true;
            }
            pending = Vector3.zero;
            Quaternion rotation = Quaternion.Slerp(startRotation, target.Facing,
                Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.82f, progress)));
            LowClimbTarget collisionTarget = Stage == HangPhase.PullUp || cornerHop ? default : target;
            if (!probe.CanMoveTraversal(motion.Position, next, rotation, collisionTarget))
            {
                machine.ChangeState(machine.FallingState);
                return;
            }
            if (progress >= 0.95f && (release || Vector3.Distance(motion.Position, destination) < 0.035f))
            {
                if (release)
                {
                    if (dropLanded)
                    {
                        if (probe.HasCloseSupport(motion.Position))
                            machine.ChangeState(machine.IdelingState);
                        else
                            player.Motor.Execute(MotionCommand.MovePose(next, rotation));
                        return;
                    }
                    bool backflip = Stage == HangPhase.Backflip;
                    machine.ChangeState(machine.FallingState);
                    if (backflip)
                        player.Motor.Execute(MotionCommand.ChangeVelocity(target.WallNormal * (2.6f * 2f / 3f) + Vector3.up * 2f));
                }
                else if (Stage == HangPhase.Catch && FastCatch && machine.Player.Input.SprintHeld &&
                    machine.ReusableData.MovementInput.y > .5f &&
                    probe.IsStandingValid(target, target.Standing, target.Facing))
                    Begin(HangPhase.PullUp, target.Standing);
                else if (Stage == HangPhase.PullUp)
                {
                    if (probe.IsStandingValid(target, motion.Position, motion.Rotation))
                    {
                        machine.ResumeStride();
                    }
                    else machine.ChangeState(machine.FallingState);
                }
                else
                    Begin(HangPhase.Idle, motion.Position);
                return;
            }
            player.Motor.Execute(MotionCommand.MovePose(next, rotation));
        }

        public void OnAnimationEnterEvent() {}
        public void OnAnimationExitEvent() {}
        public void OnAnimationTransitionEvent() {}
        public void OnTriggerEnter(Collider collider) {}
        public void OnTriggerExit(Collider collider) {}
    }
}
