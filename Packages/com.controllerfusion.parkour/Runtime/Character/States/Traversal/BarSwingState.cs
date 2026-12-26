using UnityEngine;
using GT = GripTimeline;

namespace ControllerFusion
{
    internal sealed class BarSwingState : IState
    {
        GripCore.Swing orbit;
        SwingBar lastPole;
        Vector3 poleCenter, radial, tangent;
        float turn;
        bool aiming;
        internal bool Aiming => aiming;
        float unlock;
        internal bool Vertical { get; private set; }
        internal Vector3 LeftGrip, RightGrip;
        internal Vector3 Heading => facing * Vector3.forward;
        static System.Numerics.Vector3 N(Vector3 v) => new System.Numerics.Vector3(v.x,v.y,v.z);
        static Vector3 U(System.Numerics.Vector3 v) => new Vector3(v.X,v.Y,v.Z);
        readonly PlayerMovementStateMachine machine;
        readonly LowClimbProbe probe;
        readonly Collider[] hits = new Collider[12];
        SwingBar bar;
        Vector3 forward, anchor;
        Quaternion facing;
        float radius, angle, speed, angleStep;
        SwingTuning tuning;
        PoleTuning poleTuning;
        // Bias the sinusoid towards the two reversals, with a faster bottom pass.
        static float Shape(float x) => x * (1.29f - .29f * x * x);
        float EntryPhase(float angle)
        {
            float y = angle / tuning.Amplitude, x = y;
            for (int i = 0; i < 4; ++i)
                x -= (Shape(x) - y) / (1.29f - .87f * x * x);
            return Mathf.Asin(x);
        }
        float phase;
        bool heldSprint, heldForward;
        internal bool Swinging => bar && bar.FreeSwing && !Vertical;
        internal float Phase => phase;
        internal bool ShortLink => Swinging && (bar.FlightTarget.HasValue || bar.ForwardLink);
        float entryRate;
        double poleArc;
        internal float PolePhase => Vertical ? (float)(poleArc - orbit.Current.RemainingAngle) + turn : 0;
        GT.Timeline timeline;
        long life, tick, presses;
        double travel, began, released;
        GT.Controls Keys => new GT.Controls(presses, machine.Player.Input.Movement.y > .35f);
        internal GT.Snapshot GripFrame => timeline.Current;
        internal GT.Pose DisplayPose => timeline.Sample(
            Mathf.Clamp01((float)((Time.timeAsDouble - Time.fixedTimeAsDouble) / Time.fixedDeltaTime)));
        internal float PoseAge => (float)(Time.timeAsDouble -
            (timeline.Current.Stage == GT.Stage.Attached ? began : released));

        GT.Intent Publish(GT.Window window, double eta)
        {
            if (!timeline.Step(life, tick++, Keys, travel, eta, window, out var fired))
                return GT.Intent.None;
            if (fired != GT.Intent.None) released = Time.fixedTimeAsDouble;
            return fired;
        }

        internal void AdvanceTail(bool falling)
        {
            if (timeline.Current.Stage == GT.Stage.Idle) return;
            if (falling) timeline.AdvanceAir(life, tick++);
            else timeline.Cancel(life);
        }

        const float Release = .56f;
        internal Vector3 Anchor => anchor;

        internal BarSwingState(PlayerMovementStateMachine machine, LowClimbProbe probe)
        {
            this.machine = machine;
            this.probe = probe;
        }

        internal bool TryCatch()
        {
            var p = machine.Player;
            var m = p.Motion;
            bool driving = p.Input.SprintHeld && machine.ReusableData.MovementInput.y >= .5f;
            if ((!driving && p.Input.Movement.y < -.2f) ||
                !p.Control.Allows(FusionAbility.Hang) || m.PlanarSpeed < 5 || m.VerticalSpeed < -6) return false;
            var dir = Vector3.ProjectOnPlane(m.Velocity, Vector3.up).normalized;
            int count = Physics.OverlapSphereNonAlloc(m.Position + Vector3.up * 1.55f + dir * .5f,
                1.05f, hits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            if (count == hits.Length) return false;
            for (int i = 0; i < count; i++)
            {
                if (!(hits[i] is BoxCollider box) || !box.isTrigger ||
                    !box.TryGetComponent(out SwingBar candidate) || !candidate.isActiveAndEnabled) continue;
                if (!candidate.Vertical && ((!driving && !candidate.FreeSwing) || m.VerticalSpeed < -4)) continue;
                var t = box.transform;
                var center = t.TransformPoint(box.center);
                if (candidate.Vertical)
                {
                    if (TryPole(candidate, box, center, dir)) return true;
                    continue;
                }
                float side = Vector3.Dot(m.Position - center, t.right);
                if (Mathf.Abs(t.right.y) > .01f || Mathf.Abs(side) + .32f > box.size.x * Mathf.Abs(t.lossyScale.x) * .5f) continue;
                forward = Vector3.Cross(t.right, Vector3.up).normalized;
                if (Vector3.Dot(forward, dir) < 0) forward = -forward;
                if (Vector3.Dot(forward, dir) < .88f) continue;
                anchor = center + t.right * side;
                var delta = anchor - m.Position;
                float lead = Vector3.Dot(delta, forward);
                radius = delta.magnitude;
                // Wall transfers can cover over 40 cm per tick. Keep the real swing
                // radius and angle at capture, with no root snap or global reach change.
                if (candidate.WallCatch)
                {
                    if (lead < .30f || lead > 1.14f || delta.y < 1.26f ||
                        radius < 1.45f || radius > 2.04f) continue;
                }
                else if (lead < .48f || lead > .93f || delta.y < 1.28f || radius < 1.58f || radius > 1.96f) continue;
                angle = -Mathf.Atan2(lead, delta.y);
                facing = Quaternion.LookRotation(forward);
                speed = Mathf.Clamp(Vector3.Dot(m.Velocity, forward) * .83f, 5, 8);
                // Spread the remaining arc across whole physics steps.
                float arc = Release - angle;
                int steps = Mathf.Max(1, Mathf.RoundToInt(arc * radius / (speed * Time.fixedDeltaTime)));
                angleStep = arc / steps;
                speed = radius * angleStep / Time.fixedDeltaTime;
                if (!p.Motor.BeginPoseControl()) return false;
                bar = candidate;
                Vertical = false;
                if (Swinging)
                {
                    tuning = p.Data.CaptureSwing();
                    phase = EntryPhase(angle);
                    // Carry the approach through the bottom. A neutral swing keeps its normal period.
                    entryRate = Mathf.Clamp(Vector3.Dot(m.Velocity, forward) / (radius * tuning.Amplitude * 1.29f), tuning.Rate, tuning.EntryLimit);
                    heldSprint = p.Input.SprintHeld;
                    heldForward = p.Input.Movement.y > .35f;
                }
                machine.ChangeState(this);
                return true;
            }
            return false;
        }

        bool TryPole(SwingBar pole, BoxCollider box, Vector3 center, Vector3 dir)
        {
            var p = machine.Player;
            var motion = p.Motion;
            if (pole == lastPole && Time.time < unlock) return false;
            var toPole = center - motion.Position;
            var right = Vector3.Cross(Vector3.up, dir);
            float lateral = Vector3.Dot(toPole, right);
            float lead = Vector3.Dot(toPole, dir);
            float sign = Mathf.Abs(lateral) < .08f ? (pole.PreferLeft ? -1 : 1) : Mathf.Sign(lateral);
            bool frontal = Mathf.Abs(lateral) < .64f;
            if (lead < -.25f || lead > (frontal ? .88f : .30f)) return false;
            // Redirect incoming momentum along the actual circle without snapping the root.
            var incoming = motion.Velocity;
            if (frontal)
            {
                var tangentIn = Vector3.Cross(Vector3.up, -toPole).normalized * sign;
                incoming = tangentIn * motion.PlanarSpeed + Vector3.up * motion.VerticalSpeed;
            }
            var extent = box.transform.up * (box.size.y * Mathf.Abs(box.transform.lossyScale.y) * .5f);
            var segment = new GripCore.Bar { Id = pole.GetInstanceID(), Kind = GripCore.BarKind.Vertical,
                A = N(center - extent), B = N(center + extent) };
            var input = new GripCore.Approach { Root = N(motion.Position), Velocity = N(incoming),
                Up = N(Vector3.up), Now = Time.timeAsDouble };
            var reach = GripCore.Reach.Default(segment.Kind);
            reach.MinVertical = -6;
            reach.MinRadius = .36f;
            reach.MaxRadius = 1.12f;
            reach.MinCos = .78f;
            reach.HalfSpan = .115f;
            reach.PoleGripHeight = 1.37f;
            var grip = GripCore.Selection.Evaluate(segment, input, reach);
            if (grip.Reason != GripCore.Rejection.None) return false;
            var settings = GripCore.ArcSettings.Default;
            // Keep angular speed independent of the distance at capture.
            settings.MinSpeed = .5f;
            var captured = p.Data.CapturePole();
            settings.MaxSpeed = captured.MaxSpeed(grip.Radius, pole.FreeSwing);
            settings.MaxSeconds = 1.2;
            // Correct for the sub-step offset at capture so the exit is perpendicular.
            var exit = right * sign;
            settings.PoleTravel = Vector3.Angle(U(grip.Tangent), exit) * Mathf.Deg2Rad;
            if (!GripCore.Swing.TryStart(grip, settings, out orbit) || !p.Motor.BeginPoseControl()) return false;
            poleTuning = captured;
            bar = pole;
            poleArc = settings.PoleTravel;
            Vertical = true;
            poleCenter = U(grip.Pivot);
            turn = 0;
            aiming = pole.FreeSwing || p.Input.Movement.y < .35f;
            // A held approach is not a fresh release request. Let go to stay on the pole.
            heldForward = p.Input.Movement.y > .35f;
            heldSprint = p.Input.SprintHeld;
            LeftGrip = U(grip.Left);
            RightGrip = U(grip.Right);
            anchor = (LeftGrip + RightGrip) * .5f;
            facing = Quaternion.LookRotation(dir);
            machine.ChangeState(this);
            return true;
        }

        float TurnStep(float at) => orbit.Speed *
            (1 + .32f * Mathf.Sin(at) - .08f * Mathf.Sin(2 * at)) * Time.fixedDeltaTime / radial.magnitude;

        // Predict only the loading pose. Never fire until the current heading is valid.
        double PoleEta(Vector3 view)
        {
            if (timeline.Preview(Keys) == GT.Intent.None) return .22;
            float angle = turn;
            for (float dt = Time.fixedDeltaTime; dt < .22f; dt += Time.fixedDeltaTime)
            {
                angle += TurnStep(angle);
                float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
                if (Vector3.Dot(tangent * c - radial * s, view) >= 0 &&
                    Vector3.Dot(radial * c + tangent * s, view) >= -.70f * radial.magnitude)
                    return dt;
            }
            return .22;
        }

        void OrbitStep(ControllerFusionPlayer p)
        {
            if (!bar || !bar.isActiveAndEnabled) { Drop(Heading * orbit.Speed); return; }
            if (p.Input.Movement.y < .35f) aiming = true;
            if (orbit.Current.Exit != GripCore.Release.None)
            {
                // Keep the uninterrupted P relay. Neutral input hands direction to the camera.
                if (!aiming) { Publish(GT.Window.PoleExit, 0); Drop(Heading * poleTuning.RelaySpeed); return; }
                var view = Quaternion.Euler(0, p.ViewYaw, 0) * Vector3.forward;
                // Defer a valid forward-hemisphere request if the pole itself blocks the body.
                var outward = (p.Motion.Position - poleCenter).normalized;
                bool clearExit = Vector3.Dot(Heading, view) >= 0 && Vector3.Dot(outward, view) >= -.70f;
                if (Publish(clearExit ? GT.Window.PoleExit : GT.Window.Closed, clearExit ? 0 : PoleEta(view)) != GT.Intent.None)
                {
                    bool showcase = bar.FreeSwing;
                    Drop(poleTuning.Launch(view, showcase));
                    if (showcase) machine.FallingState.BeginPoleFlight();
                    return;
                }
                float advance = TurnStep(turn);
                turn = Mathf.Repeat(turn + advance, 2 * Mathf.PI);
                float c = Mathf.Cos(turn), s = Mathf.Sin(turn);
                var target = poleCenter + radial * c + tangent * s;
                facing = Quaternion.LookRotation(tangent * c - radial * s);
                if (!probe.CanMoveTraversal(p.Motion.Position, target, facing, default)) { Drop(Vector3.zero); return; }
                travel += advance;
                p.Motor.Execute(MotionCommand.MovePose(target, facing));
                return;
            }
            // Time-warp the constrained orbit, preserving its endpoint and swept collision check.
            double duration = orbit.Current.Elapsed + orbit.Current.RemainingSeconds;
            float progress = duration > 0 ? (float)(orbit.Current.Elapsed / duration) : 1;
            float tempo = bar.FreeSwing ? .84f + .55f * Mathf.Sin(progress * Mathf.PI) : 1;
            if (!orbit.TryPropose(Time.fixedDeltaTime * tempo, true, out var proposal)) { Drop(Vector3.zero); return; }
            var next = U(proposal.Next.Root);
            facing = Quaternion.LookRotation(U(proposal.Next.Velocity));
            bool clear = probe.CanMoveTraversal(p.Motion.Position, next, facing, default);
            if (!orbit.Commit(proposal, clear) || !clear) { Drop(Vector3.zero); return; }
            travel = System.Math.Max(travel, poleArc - orbit.Current.RemainingAngle);
            Publish(GT.Window.Closed, orbit.Current.RemainingSeconds / tempo);
            if (orbit.Current.Exit != GripCore.Release.None)
            {
                radial = next - poleCenter;
                tangent = Heading * radial.magnitude;
                turn = 0;
            }
            p.Motor.Execute(MotionCommand.MovePose(next, facing));
        }

        public void PhysicsUpdate()
        {
            var p = machine.Player;
            if (Vertical) { OrbitStep(p); return; }
            if (Swinging && bar.isActiveAndEnabled)
            {
                // Preserve amplitude indefinitely. Consume a tap only on a forward crest.
                bool direct = timeline.Preview(Keys) == GT.Intent.Direct;
                float rate = direct ? Mathf.Lerp(entryRate, tuning.Rate, Mathf.SmoothStep(0, 1, phase / .48f)) : tuning.Rate;
                float nextPhase = phase + Time.fixedDeltaTime * rate;
                const float crest = Mathf.PI * .5f;
                // Carry continuous input out on the upswing, before speed dies at the crest.
                var window = phase < crest && nextPhase >= crest ? GT.Window.ForwardCrest :
                    phase >= 0 && nextPhase >= tuning.DirectPhase && phase < crest ? GT.Window.Upswing : GT.Window.Closed;
                float remaining = (direct ? tuning.DirectPhase : crest) - nextPhase;
                if (remaining < 0 && window == GT.Window.Closed) remaining += 2 * Mathf.PI;
                travel += nextPhase - phase;
                var fired = Publish(window, Mathf.Max(0, remaining / rate));
                if (fired != GT.Intent.None)
                {
                    var origin = p.Motion.Position;
                    Vector3? target = bar.FlightTarget - origin;
                    Vector3? link = null;
                    if (!target.HasValue && fired == GT.Intent.Buffered && bar.ForwardLink && bar.ForwardLink.isActiveAndEnabled)
                        link = bar.ForwardLink.transform.position - origin;
                    var velocity = tuning.Launch(forward, target, link, Physics.gravity.y, Time.fixedDeltaTime);
                    bool linked=bar.PreserveTransfer && bar.FlightTarget.HasValue;
                    Drop(velocity);
                    if (linked) machine.FallingState.BeginBarTransfer(velocity);
                    return;
                }
                phase = Mathf.Repeat(nextPhase + Mathf.PI, Mathf.PI * 2) - Mathf.PI;
                float shaped = Shape(Mathf.Sin(phase));
                angle = tuning.Amplitude * shaped + tuning.Extra * Mathf.Pow(Mathf.Max(0, shaped), 3);
            }
            else
            {
                if (!bar || !bar.isActiveAndEnabled || angle >= Release - .00001f || !p.Input.SprintHeld)
                {
                    Drop((forward * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle)) * speed);
                    return;
                }
                angle = Mathf.Min(Release, angle + angleStep);
            }
            Vector3 next = anchor + radius * (forward * Mathf.Sin(angle) - Vector3.up * Mathf.Cos(angle));
            if (!probe.CanMoveTraversal(p.Motion.Position, next, facing, default))
            {
                Drop(Vector3.zero);
                return;
            }
            p.Motor.Execute(MotionCommand.MovePose(next, facing));
        }

        void Drop(Vector3 velocity)
        {
            machine.ChangeState(machine.FallingState);
            machine.Player.Motor.Execute(MotionCommand.SetVelocity(velocity));
        }

        public void Exit()
        {
            machine.Player.Input.DashStarted -= Request;
            if (timeline.Current.Stage == GT.Stage.Attached) timeline.Cancel(life);
            if (Vertical) { lastPole = bar; unlock = Time.time + poleTuning.RecatchDelay; }
            machine.Player.Motor.EndPoseControl();
        }
        public void Enter()
        {
            timeline.Reset();
            if (!Swinging && !Vertical) return;
            tick = 0;
            travel = 0;
            began = Time.fixedTimeAsDouble;
            int side = Vertical && RightGrip.y > LeftGrip.y ? 1 : -1;
            timeline.Begin(++life, tick, Vertical ? GT.Bar.Vertical : GT.Bar.Horizontal,
                side, Keys, Time.fixedDeltaTime, Vertical ? 0 : phase);
            machine.ClearWallJump();
            machine.Player.Input.DashStarted += Request;
        }
        void Request() => presses++;
        public void HandleInput()
        {
            if (!Swinging && !Vertical) return;
            if (Vertical && machine.Player.Input.Movement.y < .35f) aiming = true;
            var input = machine.Player.Input;
            bool pressing = input.Movement.y > .35f;
            if ((pressing && !heldForward) || input.JumpPressed || (input.SprintHeld && !heldSprint)) Request();
            heldForward = pressing;
            heldSprint = input.SprintHeld;
        }
        public void Update() {}
        public void OnAnimationEnterEvent() {}
        public void OnAnimationExitEvent() {}
        public void OnAnimationTransitionEvent() {}
        public void OnTriggerEnter(Collider collider) {}
        public void OnTriggerExit(Collider collider) {}
    }
}
