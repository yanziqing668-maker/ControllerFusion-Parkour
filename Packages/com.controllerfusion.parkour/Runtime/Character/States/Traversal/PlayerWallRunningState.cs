using ControllerFusion.ActionCore;
using UnityEngine;

namespace ControllerFusion
{
    internal sealed class PlayerWallRunningState : PlayerAirborneState
    {
        private const float Duration = WallTraversalSurface.StandardSeconds;
        private const float StandOff = 0.075f;
        private readonly WallContactProbe probe;
        private WallContact contact;
        private Vector3 travelDirection;
        private float elapsed, gripOpens;
        private float speed;
        private readonly Arbiter grips = new Arbiter(1);
        private long gripSequence;
        private bool sampledGrip, neutralLastStep;
#if UNITY_EDITOR
        internal enum WallExit : byte { Floor, LostKick, LostFall, Kick, Rise, Direction, Timeout, Continue }
        internal struct WallStep
        {
            internal long Sequence;
            internal double FixedTime;
            internal int Frame, Previous, Candidate;
            internal Vector3 Input, Position, Velocity;
            internal float NormalDot, Along, Outward, Elapsed, Limit, Delta, Distance;
            internal bool Sprint, ConfirmedBend, BufferedNeutral;
            internal WallExit Result;
        }
        internal readonly WallStep[] Steps = new WallStep[512];
        internal long StepCount;

        private static int SurfaceId(WallContact c) => c.Surface ? c.Surface.GetInstanceID() : 0;
        private static void Observe(ref WallStep step, Vector3 input, WallContact prior, WallContact next, bool accepted)
        {
            var used = accepted ? next : prior;
            step.Input = input;
            step.Candidate = SurfaceId(next);
            step.Distance = next.Distance;
            step.NormalDot = next.Surface ? Vector3.Dot(prior.Normal, next.Normal) : float.NaN;
            step.Along = Vector3.Dot(input, used.Tangent);
            step.Outward = Vector3.Dot(input, used.Normal);
            step.Result = accepted ? WallExit.Kick : WallExit.LostKick;
        }
#endif

        // An input frame can be shorter than a physics step. Keep one inward
        // pulse until the next solve, never beyond the current wall instance.
        public override void HandleInput()
        {
            var player = stateMachine.Player;
            Vector3 input = stateMachine.WallMoveDirection;
            float inward = Vector3.Dot(input, -contact.Normal);
            if (player.GroundPreview == null || !player.Input.SprintHeld ||
                !player.Control.Allows(FusionAbility.Hang) || input.sqrMagnitude < .01f || inward < -.2f)
            {
                sampledGrip = false;
                grips.Reset();
            }
            else if (inward > .48f) sampledGrip = true;
        }


        public int AnimationSide { get; private set; }

        public PlayerWallRunningState(PlayerMovementStateMachine stateMachine, WallContactProbe probe)
            : base(stateMachine)
        {
            this.probe = probe;
        }

        public void StartRun(WallContact entry, float entrySpeed, bool transfer)
        {
            grips.Reset();
            // Give the receiving foot a stride before pulling up on the opposite wall.
            sampledGrip = false;
            gripOpens = transfer ? .30f : .08f;
            contact = entry;
            travelDirection = entry.Tangent;
            speed = entry.Surface.CruiseSpeed > 0 ? entry.Surface.CruiseSpeed : stateMachine.Player.Momentum.WallRun(entrySpeed);
            elapsed = 0f;
            neutralLastStep = false;
            AnimationSide = entry.Side;
            stateMachine.ChangeState(this);
        }

        // Queue an inward tap during the first wall steps. A kick still takes
        // priority. Turning away cancels immediately, even before the ledge opens.
        private bool TryBufferedRise(Vector3 input)
        {
            float inward = Vector3.Dot(input, -contact.Normal);
            var player = stateMachine.Player;
            if (!player.Input.SprintHeld || inward < -.2f || input.sqrMagnitude < .01f ||
                !player.Control.Allows(FusionAbility.Hang))
            {
                grips.Reset();
                return false;
            }

            bool requested = sampledGrip || inward > .48f;
            sampledGrip = false;
            double now = Time.fixedTimeAsDouble;
            var context = new Context(grips.Generation, grips.Generation, now, Activity.WallRun,
                elapsed + 1e-6f >= gripOpens, true, true);
            // Expire the old request before refreshing a held direction.
            if (grips.Propose(context, out var proposal) != Reason.Ok)
            {
                if (!requested || grips.Submit(grips.Generation, ++gripSequence,
                    now, Intent.Grab, 0, Mathf.Max(.16f, gripOpens - elapsed + .06f)) != Reason.Ok ||
                    grips.Propose(context, out proposal) != Reason.Ok) return false;
            }
            bool accepted = stateMachine.TrySideRise(contact);
            grips.Complete(proposal, context, accepted);
            return accepted;
        }

        internal static bool HasRunDirection(Vector3 input, WallContact contact) =>
            Vector3.Dot(input, contact.Tangent) >= 0.25f && Vector3.Dot(input, contact.Normal) <= 0.8f;

        public override void PhysicsUpdate()
        {
            var player = stateMachine.Player;
            MotionSnapshot motion = player.Motion;
#if UNITY_EDITOR
            ref WallStep step = ref Steps[(int)(StepCount % Steps.Length)];
            step = new WallStep
            {
                Sequence = ++StepCount, FixedTime = Time.fixedTimeAsDouble, Frame = Time.frameCount,
                Previous = SurfaceId(contact), Elapsed = elapsed, Delta = Time.fixedDeltaTime,
                Limit = contact.Surface ? contact.Surface.RunSeconds : float.NaN,
                Position = motion.Position, Velocity = motion.Velocity, Sprint = player.Input.SprintHeld,
                Result = WallExit.Floor
            };
#endif
            if (motion.Velocity.y <= 0f && probe.HasFloor(motion, 0.12f))
            {
                stateMachine.ChangeState(stateMachine.LightLandingState);
                return;
            }

            Vector3 input = stateMachine.WallMoveDirection;
            bool found = probe.TryFollow(motion, contact, out WallContact next);
            // A single missed center ray on a curved mesh must still have physical support ahead.
            if (!found && !next.Surface && HasRunDirection(input, contact))
            {
                found = probe.TryConfirmBend(motion, contact, out next);
#if UNITY_EDITOR
                step.ConfirmedBend = found;
#endif
            }
            if (!found)
            {
#if UNITY_EDITOR
                Observe(ref step, input, contact, next, false);
#endif
                if (contact.Surface && contact.Surface.KickTarget && elapsed > .35f &&
                    contact.Surface.TryLaunch(motion.Position,contact,out _))
                {
                    if (stateMachine.TryWallKick(contact)) return;
                    stateMachine.AllowKickAfterFinishedRun(contact);
                }
#if UNITY_EDITOR
                step.Result = WallExit.LostFall;
#endif
                Fall(motion.Velocity, HasRunDirection(input, contact));
                return;
            }

#if UNITY_EDITOR
            Observe(ref step, input, contact, next, true);
#endif
            if (next.Side != contact.Side)
            {
                grips.Reset();
                sampledGrip = false;
                AnimationSide = next.Side;
            }
            contact = next;
            if (stateMachine.TryWallKick(contact))
                return;

#if UNITY_EDITOR
            step.Result = WallExit.Rise;
#endif
            if (player.GroundPreview != null && TryBufferedRise(input))
                return;
            // One neutral sample during a held run is enough to lose the wall permanently.
            // Never mask steering away, timeouts, or loss of physical contact.
            bool neutral = input.sqrMagnitude < .0001f;
            bool buffered = neutral && !neutralLastStep && elapsed > 0f && Time.fixedDeltaTime <= .025f;
            neutralLastStep = neutral;
#if UNITY_EDITOR
            step.BufferedNeutral = buffered;
#endif
            if (!buffered && !HasRunDirection(input, contact))
            {
#if UNITY_EDITOR
                step.Result = WallExit.Direction;
#endif
                Fall(motion.Velocity);
                return;
            }

            float duration = contact.Surface.RunSeconds;
            if (elapsed >= duration)
            {
#if UNITY_EDITOR
                step.Result = WallExit.Timeout;
#endif
                stateMachine.AllowKickAfterFinishedRun(contact);
                Fall(motion.Velocity, true);
                return;
            }

#if UNITY_EDITOR
            step.Result = WallExit.Continue;
#endif
            float dt = Time.fixedDeltaTime;
            elapsed += dt;
            travelDirection = Vector3.RotateTowards(travelDirection, contact.Tangent, 12f * dt, 0f);
            float correction = Mathf.Clamp((probe.Radius + StandOff - contact.Distance) * 11f, -3f, 2f);
            float verticalSpeed = Mathf.Lerp(1.7f, -1.25f, elapsed / duration) * (Duration / duration);
            player.Motor.Execute(MotionCommand.SetVelocity(
                contact.Tangent * speed + contact.Normal * correction + Vector3.up * verticalSpeed));
            player.Motor.Execute(MotionCommand.RotateTo(Quaternion.LookRotation(travelDirection)));
        }

        protected override void OnContactWithGround(Collider collider)
        {
            var motion = stateMachine.Player.Motion;
            if (motion.Velocity.y <= 0f && probe.HasFloor(motion, 0.12f))
                base.OnContactWithGround(collider);
        }

        private void Fall(Vector3 velocity, bool coast = false)
        {
            bool drive = coast && elapsed >= .35f && stateMachine.Player.Input.SprintHeld &&
                Vector3.Dot(velocity, contact.Tangent) >= 6f;
            stateMachine.ChangeState(stateMachine.FallingState);
            if (drive)
            {
                stateMachine.FallingState.BeginRunout(contact.Tangent);
                var player = stateMachine.Player;
                var launch=contact.Surface.DepartureVelocity;
                if (launch.sqrMagnitude>0 && Vector3.Dot(launch,contact.Tangent)>0)
                {
                    stateMachine.Player.Motor.Execute(MotionCommand.SetVelocity(launch));
                    return;
                }
                // Short landings keep their line. A clear deep exit gets a push away from the wall.
                if (!Physics.Raycast(player.Motion.Position + Vector3.up * .1f, Vector3.down, 4f,
                    player.LayerData.GroundLayer, QueryTriggerInteraction.Ignore) &&
                    !Physics.SphereCast(player.Motion.Position + Vector3.up, .28f, contact.Normal,
                        out _, 1.1f, player.LayerData.GroundLayer, QueryTriggerInteraction.Ignore))
                    velocity += contact.Normal * 3.2f;
            }
            stateMachine.Player.Motor.Execute(MotionCommand.SetVelocity(velocity));
        }
    }
}
