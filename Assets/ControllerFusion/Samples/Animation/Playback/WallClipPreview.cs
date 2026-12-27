using UnityEngine;

namespace ControllerFusion.Samples
{
    // Coordinates per-frame pose choices and late bone alignment. MotionSession owns asset lifetime.
    public sealed class WallClipPreview : System.IDisposable
    {
        private readonly Animator animator;
        private long lastTouchLife;
        public Vector3? CrossbarTouch { get; private set; }
        private Vector3 gripPoint, poleLeft, poleRight;
        private bool pole, wasSwinging, crossbar, wasAiming, shortLink;
        private float linkAge = 1;
        private Vector3 linkTarget;
        private int linkWall;
        private float linkTurn;
        private float kickTime, transferTime, barTime;
        private bool transferFlip;
        private GrappleFlight grappleFlight;
        private float gripWeight, style, orbitAge;
        private float gather, gatherMiss;
        private float poleFlightAge, accent, poleSide;
        private bool poleFlight, dive, drivingOut;
        private float driveAge;
        private BlendPose poleChoice;
        private readonly AirPoseProbe airProbe;
        private static readonly int Action = Animator.StringToHash("WallAction");
        private static readonly int Left = Animator.StringToHash("Base Layer.Wall.Run Left");
        private static readonly int Right = Animator.StringToHash("Base Layer.Wall.Run Right");
        private static readonly int Dash = Animator.StringToHash("Base Layer.Grounded.Dash");
        private static readonly int WalkStop = Animator.StringToHash("Base Layer.Grounded.Stopping.LightStop");
        private static readonly int JogStop = Animator.StringToHash("Base Layer.Grounded.Stopping.MediumStop");
        private static readonly int SprintStop = Animator.StringToHash("Base Layer.Grounded.Stopping.HardStop");
        private static readonly int Jump = Animator.StringToHash("Base Layer.Airborne.Jump");
        private static readonly int Fall = Animator.StringToHash("Base Layer.Airborne.Falling Idle");
        private static readonly int Land = Animator.StringToHash("Base Layer.Grounded.Landing.LightLanding");
        private static readonly int Roll = Animator.StringToHash("Base Layer.Grounded.Landing.Sprinting Forward Roll");
        private readonly ControllerFusionPlayer player;
        private FrameCore.Pose lastState;
        private Vector3 lastAirVelocity;
        private bool lastAirIntent;
        private int previous;
        private float crossingUntil;
        private float filteredHeight;
        private bool tracking;
        private Vector3 offset;
        private readonly Transform hips, leftFoot, rightFoot;
        private readonly MotionSession session;
        private readonly GroundMotionPreview ground;
        private readonly GroundContact contact;
        private float settleTime, landingSpeed;
        private float settleVault;
        private bool tallVault;
        private float pushAge, pushPower, bankPose;
        private bool landingStop, changed;
        private float transitionDuration;
        private bool settling, hardStop, freeJump;
        private static readonly int Locomotion = Animator.StringToHash("Base Layer.Grounded.Moving.Locomotion");
        readonly MotionSet motions;
        private readonly GroundBlend blend;
        private readonly JumpSelection jumpsAtEntry;
        private readonly AirStyleProbe Style = new AirStyleProbe();
        public float LayerWeight => blend.Weight;
        public bool AutoStyle { get; set; } = true;
        public string Selection { get; private set; } = "Ready";
        private Vector3 approach;
        private Vector3 startPoint;
        public string MotionLabel { get; private set; } = "READY";
        public float Entry { get; private set; }
        public float Travel { get; private set; }
        public bool Active => session.Active;
        public MotionSet Settings => session.Settings;
        public GrappleStyle GrappleStyle => session.Art.grapple;

        public static WallClipPreview Create(Animator animator)
        {
            var session = MotionSession.Create(animator);
            if (session == null) return null;
            try { return new WallClipPreview(animator, session); }
            catch { session.Dispose(); throw; }
        }

        private WallClipPreview(Animator target, MotionSession session)
        {
            this.session = session;
            animator = target;
            player = target.GetComponent<ControllerFusionPlayer>();
            airProbe = new AirPoseProbe(player);
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            motions = session.Settings;
            ground = session.Ground;
            contact = session.Contact;
            blend = session.Blend;
            jumpsAtEntry = new JumpSelection(motions);
        }

        static string AirLabel(BlendPose take,bool wall)=>take switch {
            BlendPose.SideTwist=>wall?"CROSS TWIST":"SWING TWIST",
            BlendPose.SideAir=>wall?"CROSS SIDE":"SWING SIDE",
            BlendPose.Layout=>wall?"CROSS LAYOUT":"SWING FLIGHT",
            _=>wall?"CROSS FLIP":"SWING FLIP"
        };

        public void Update(in AirStyleInput input)
        {
            if (!session.Active) return;
            int action = animator.GetInteger(Action);
            var sample = player.MotionFrames.Current;
            if (!sample.Has(FrameCore.Valid.Decision | FrameCore.Valid.Presentation)) return;
            FrameCore.Pose state = sample.Choice.Pose;
            if (state == FrameCore.Pose.Falling || state == FrameCore.Pose.Jumping)
            {
                blend.ClearLanding();
                lastAirVelocity = sample.Has(FrameCore.Valid.Motion | FrameCore.Valid.Input)
                    ? new Vector3(sample.Body.Velocity.X,sample.Body.Velocity.Y,sample.Body.Velocity.Z)
                    : new Vector3(0,float.NaN,0);
                lastAirIntent = sample.Input.Move.LengthSquared() > .01f;
            }
            else if (lastState == FrameCore.Pose.Falling || lastState == FrameCore.Pose.Jumping)
            {
                bool eligible = state == FrameCore.Pose.LightLanding || state == FrameCore.Pose.Sprinting ||
                    state == FrameCore.Pose.Walking || state == FrameCore.Pose.Running;
                if (eligible) blend.PrepareLanding(lastAirVelocity, lastAirIntent);
            }
            if (state == FrameCore.Pose.Vault && lastState != state)
                tallVault = player.VaultAnchor.y - player.Motion.Position.y > .94f;
            settleVault = state == FrameCore.Pose.Vault ? settleVault + Time.deltaTime : 0;
            if (state == FrameCore.Pose.Jumping) freeJump = action == 0;
            else if (state != FrameCore.Pose.Falling) freeJump = false;
            session.UpdateGait(state);
            bool sprint = state == FrameCore.Pose.Sprinting;
            bool moving = sprint || state == FrameCore.Pose.Running || state == FrameCore.Pose.Walking;
            bool recovery = state == FrameCore.Pose.LightStopping || state == FrameCore.Pose.MediumStopping
                || state == FrameCore.Pose.HardStopping || state == FrameCore.Pose.LightLanding;
            bool resting = recovery || state == FrameCore.Pose.Idle;
            if (!moving) ground.CancelTurn();
            var turn = ground.TakeTurn();
            bool resume = moving && (lastState == FrameCore.Pose.Rising || lastState == FrameCore.Pose.Vault || lastState == FrameCore.Pose.Rolling);
            if (sample.View.Carry != FrameCore.Carry.None) MotionLabel = sample.View.Carry == FrameCore.Carry.Roll ? "ROLL" : "VAULT";
            if (resume)
            {
                MotionLabel = sprint ? "RESUME SPRINT" : "RESUME MOVE";
                animator.CrossFadeInFixedTime(Locomotion, .14f, 0, .08f);
            }
            bool sliding = state == FrameCore.Pose.Sliding || state == FrameCore.Pose.Rising;
            if (state == FrameCore.Pose.Rising && lastState != state)
            {
                blend.Play(BlendPose.Rise, player.ActiveHang.RiseDuration);
                MotionLabel = "WALL RISE";
            }
            else if (sliding && lastState != state)
            {
                blend.Play(BlendPose.Slide, player.Momentum.SlideDuration);
                MotionLabel = "SLIDE";
            }
            bool dash = state == FrameCore.Pose.Dashing;
            bool launch = moving && lastState == FrameCore.Pose.Idle;
            if ((dash && lastState != state) || launch || resume)
            {
                pushAge = 0;
                pushPower = dash ? 1f : state == FrameCore.Pose.Walking ? .22f : .58f;
            }
            if ((!moving && !dash) || turn != 0 || action != 0) pushPower = 0;
            pushAge += Time.deltaTime;
            if (turn != 0)
            {
                bool pivot = turn == BlendPose.PivotLeft || turn == BlendPose.PivotRight;
                blend.Play(turn);
                MotionLabel = pivot ? "180 BRAKE" : "90 ARC";
            }
            if (moving && landingStop && settleTime < .6f)
            {
                // Keep the in-flight landing transition. A second crossfade while
                // replacing the boost override can sample an unbound humanoid pose.
                contact.ResumeRun();
            }
            if (!resting || (state != lastState && recovery))
            {
                if (recovery)
                {
                    MotionLabel = state == FrameCore.Pose.LightLanding ? "LAND" : "STOP";
                    startPoint = animator.transform.position;
                    Travel = 0;
                    Entry = player.Motion.PlanarSpeed;
                }
                landingStop = state == FrameCore.Pose.LightLanding;
                landingSpeed = landingStop ? player.Motion.PlanarSpeed : 0;
                hardStop = state == FrameCore.Pose.HardStopping;
                contact.ResetFeet();
                settleTime = 0;
                settling = false;
            }
            if (recovery)
                Travel = Vector3.ProjectOnPlane(animator.transform.position - startPoint, Vector3.up).magnitude;
            if (animator.isActiveAndEnabled)
            {
                if (recovery || settling) settleTime += Time.deltaTime;
                if (recovery && !settling)
                {
                    bool land = state == FrameCore.Pose.LightLanding;
                    float delay = land ? Mathf.Lerp(.12f, .24f, Mathf.InverseLerp(2, 8.6f, landingSpeed)) : hardStop ? .48f :
                        state == FrameCore.Pose.MediumStopping ? .33f : .23f;
                    if (settleTime >= delay)
                    {
                        settling = true;
                        if (land) blend.PlayLanding(BlendPose.LandingIdle); else blend.Play(BlendPose.Idle);
                    }
                }
                if (launch)
                    blend.Play(state == FrameCore.Pose.Walking ? BlendPose.WalkStart : BlendPose.JogStart);
                if (moving && (lastState == FrameCore.Pose.Falling || lastState == FrameCore.Pose.Jumping))
                {
                    animator.CrossFadeInFixedTime(Locomotion, .135f, 0, 0);
                    blend.PlayLanding(sprint ? BlendPose.SprintLand : BlendPose.Land);
                    MotionLabel = sprint ? "LAND DRIVE" : "LAND RUN";
                }
                bool wideKick = Mathf.Abs(action)==2 && player.Motion.PlanarSpeed > (motions ? motions.kickSpeed : 11.5f);
                if (Mathf.Abs(action) == 2 && previous != action)
                {
                    // Jumping clears its intent at the apex. Latch just this take-off,
                    // so a bar and an opposing wall use different choreography.
                    kickTime = 0;
                    transferTime = player.CrossingSeconds;
                    barTime = player.BarFlightSeconds;
                    transferFlip = false;
                    if (transferTime > 0) MotionLabel = "WALL TRANSFER";
                    // A full weave has time for the original directional flip.
                    // Keep the step for short hops and for unavailable takes.
                    if (wideKick && session.Art.transfer.AllowsTurn(transferTime))
                    {
                        var take = motions ? MotionSet.PoseFor(motions.Kick(action)) : action<0 ? BlendPose.SideTwist : BlendPose.FrontAir;
                        if (blend.StartAir(take, barTime))
                        {
                            transferFlip = transferTime > 0;
                            MotionLabel = AirLabel(take,true);
                        }
                    }
                }
                if (freeJump && state == FrameCore.Pose.Jumping && lastState != state)
                {
                    bool front = input.Front;
                    bool side = input.Side;
                    var variant = BlendPose.None;
                    Selection = "Tuck";
                    Style.ResetSample(approach.magnitude);
                    if (front || side)
                    {
                        variant = Style.Manual(front);
                        Selection = front ? "Manual front" : "Manual side";
                    }
                    else if (AutoStyle && lastState == FrameCore.Pose.Sprinting)
                    {
                        variant = Style.Choose(player, approach);
                        Selection = Style.Reason;
                    }
                    variant = jumpsAtEntry.Pick(variant, front, side, approach, sample.Input.Move, Style.Clearance);
                    if (variant != BlendPose.None && blend.StartAir(variant))
                    {
                        player.BeginPreviewFlight(false);
                        MotionLabel = variant switch
                        {
                            BlendPose.Layout => "LAYOUT", BlendPose.SideTwist => "SIDE TWIST",
                            BlendPose.FrontAir => "FRONT AIR", _ => "SIDE AIR"
                        };
                    }
                    else
                    {
                        MotionLabel = "LIFT";
                        if (lastState == FrameCore.Pose.Sprinting) player.BeginPreviewFlight(true);
                    }
                }
                if (moving) approach = Vector3.ProjectOnPlane(player.Motion.Velocity, Vector3.up);
                if (Mathf.Abs(previous) == 1 && action == 0 && state == FrameCore.Pose.Falling)
                {
                    if (airProbe.RoomForWallRoll() && blend.StartWallRoll())
                        MotionLabel = "WALL AIR ROLL";
                    else
                    {
                        blend.Play(previous < 0 ? BlendPose.ExitLeft : BlendPose.ExitRight);
                        MotionLabel = "WALL EXIT";
                    }
                }
                bool hanging = player.SwingPhase.HasValue || player.PoleHeading.HasValue;
                if (hanging && !wasSwinging) { style = 0; poleChoice = BlendPose.None; }
                if (player.PoleAiming)
                {
                    if (input.Front) poleChoice = BlendPose.FrontAir;
                    else if (input.Side) poleChoice = BlendPose.SideAir;
                }
                if (player.SwingPhase.HasValue)
                {
                    float side = input.SwingSide;
                    if (side != 0) style = Mathf.MoveTowards(style, side, Time.deltaTime * 6);
                }
                if (hanging)
                {
                    shortLink = player.ShortSwingLink;
                    linkAge = 1;
                    if (!wasSwinging)
                    {
                        linkWall = 0;
                        if (player.SwingDestination is Vector3 target)
                        {
                            linkTarget = target;
                            linkWall = airProbe.ReceivingSide(target, animator.transform.right);
                        }
                        blend.Play(BlendPose.HangSwing);
                    }
                }
                else if (state != FrameCore.Pose.Falling || action != 0) linkAge = 1;
                else linkAge += Time.deltaTime;
                if (wasSwinging && !hanging && !pole && state == FrameCore.Pose.Falling)
                {
                    // A linked wall can accept a compact tuck. A bar needs the hands early.
                    if (shortLink)
                    {
                        linkAge = linkTurn = 0;
                        MotionLabel = "LINK REACH";
                        if (linkWall != 0 && AutoStyle)
                        {
                            var motion = player.Motion;
                            float speed = motion.PlanarSpeed;
                            var delta = Vector3.ProjectOnPlane(linkTarget - motion.Position, Vector3.up);
                            float arrival = Vector3.Dot(delta, motion.Velocity) / Mathf.Max(.01f, speed * speed);
                            float budget = arrival - session.Art.handoff.wallFade;
                            if (budget >= .52f && budget < 1f && blend.StartAir(BlendPose.FrontAir, turnSeconds: budget))
                            {
                                linkTurn = budget;
                                MotionLabel = "LINK FLIP";
                            }
                        }
                    }
                    else
                    {
                        var take=motions ? MotionSet.PoseFor(motions.Bar(style)) :
                            Mathf.Abs(style)>.6f ? BlendPose.SideTwist : BlendPose.Layout;
                        if(blend.StartAir(take)) MotionLabel=AirLabel(take,false);
                    }
                }
                if (wasAiming && !player.PoleHeading.HasValue && state == FrameCore.Pose.Falling &&
                    player.Motion.Velocity.y > 1)
                {
                    poleFlight = true;
                    poleFlightAge = accent = 0;
                    var take = poleChoice != BlendPose.None ? poleChoice :
                        motions ? MotionSet.PoseFor(motions.Pole(poleSide)) :
                        poleSide > 0 ? BlendPose.SideTwist : BlendPose.Layout;
                    dive = take == BlendPose.FrontAir || take == BlendPose.Layout;
                    blend.StartAir(take);
                    MotionLabel = take switch
                    {
                        BlendPose.FrontAir => "POLE FRONT", BlendPose.SideAir => "POLE SIDE",
                        BlendPose.Layout => "POLE LAYOUT", _ => "POLE TWIST"
                    };
                }
                if (poleFlight && (moving || state == FrameCore.Pose.LightLanding))
                {
                    drivingOut = true;
                    driveAge = 0;
                }
                if (state != FrameCore.Pose.Falling || hanging) poleFlight = false;
                if (drivingOut)
                {
                    driveAge += Time.deltaTime;
                    if (driveAge >= .38f || (!moving && state != FrameCore.Pose.LightLanding) || action != 0)
                    {
                        drivingOut = false;
                        if (moving && MotionLabel == "DRIVE OUT") MotionLabel = sprint ? "SPRINT" : "RUN";
                    }
                }
                UpdateGrapple(state, action, hanging);
                if (poleFlight) poleFlightAge += Time.deltaTime;
                wasAiming = player.PoleAiming;
                wasSwinging = hanging;
                blend.Tick(moving && action == 0, resting && action == 0, sliding, wideKick || ((freeJump || state == FrameCore.Pose.Falling) && action == 0),
                    player.ActiveHang?.Progress ?? 0, hanging || state == FrameCore.Pose.Grappling);
            }
            // A low second kick reaches its apex before the next wall. Keep the crossing
            // pose through that short descent without extending the physical jump.
            if (Mathf.Abs(action) == 2 && previous != action)
                crossingUntil = Time.time + Mathf.Max(.39f, player.CrossingSeconds + .06f);
            if (action == 0 && Mathf.Abs(previous) == 2 && state == FrameCore.Pose.Falling
                && Time.time < crossingUntil)
            {
                action = previous;
                animator.SetInteger(Action, action);
            }
            // A dash transition can otherwise consume most of the first wall contact.
            if (action != previous && Mathf.Abs(action) == 1)
            {
                float phase = session.Art.wall.entryPhase;
                animator.CrossFadeInFixedTime(action < 0 ? Left : Right, session.Art.handoff.wallFade,
                    0, phase * session.WallCycle);
            }
            if ((state != lastState || previous != 0) && action == 0)
            {
                switch (state)
                {
                    case FrameCore.Pose.LightStopping: animator.CrossFadeInFixedTime(WalkStop, .085f, 0, 0f); break;
                    case FrameCore.Pose.MediumStopping: animator.CrossFadeInFixedTime(JogStop, .09f, 0, 0f); break;
                    case FrameCore.Pose.HardStopping: animator.CrossFadeInFixedTime(SprintStop, .09f, 0, 0f); break;
                    case FrameCore.Pose.Dashing: animator.CrossFadeInFixedTime(Dash, 0.08f, 0, 0f); break;
                    case FrameCore.Pose.Jumping: animator.CrossFadeInFixedTime(Jump, 0.055f, 0, 0f); break;
                    case FrameCore.Pose.Grappling:
                        animator.CrossFadeInFixedTime(Fall, GrappleStyle.reachTime, 0, 0f);
                        MotionLabel = "GRAPPLE";
                        break;
                    case FrameCore.Pose.Falling:
                        if (lastState == FrameCore.Pose.Grappling) MotionLabel = "RELEASE";
                        else animator.CrossFadeInFixedTime(Fall, 0.14f, 0, 0f);
                        break;
                    case FrameCore.Pose.LightLanding: animator.CrossFadeInFixedTime(Land, .185f, 0, .125f); break;
                    case FrameCore.Pose.Rolling: animator.CrossFadeInFixedTime(Roll, 0.08f, 0, 0f); break;
                }
            }
            changed = state != lastState || action != previous;
            // Contact-locked climbs, hanging and wall actions own their exact pose.
            bool free = moving || resting || state == FrameCore.Pose.Grappling || state == FrameCore.Pose.Dashing ||
                state == FrameCore.Pose.Jumping || state == FrameCore.Pose.Falling ||
                state == FrameCore.Pose.Rolling;
            transitionDuration = !free || action != 0 ? 0 : resting ? .22f : moving ? .16f : .105f;
            lastState = state;
            previous = action;
        }

        private void UpdateGrapple(FrameCore.Pose state, int action, bool hanging)
        {
            if (state == FrameCore.Pose.Grappling && player.GrappleAnchor is Vector3 point)
                blend.Swing(point - hips.position, lastState != state);
            if (state != FrameCore.Pose.Falling || action != 0 || hanging || !AutoStyle)
            {
                grappleFlight = default;
                return;
            }
            // Targeting resumes on the first free frame after release.
            if (lastState == FrameCore.Pose.Grappling)
            {
                grappleFlight.Begin();
                return;
            }
            if (!grappleFlight.Active) return;
            var take = grappleFlight.Next(player, airProbe, GrappleStyle, Time.deltaTime);
            if (take != BlendPose.None && blend.StartAir(take, turnSeconds: GrappleStyle.turnSeconds))
                MotionLabel = AirLabel(take, false);
        }

        // Keep the sampled ankles on the visible side of the wall. Never move the Rigidbody.
        public void AlignPose(LayerMask layers)
        {
            CrossbarTouch = null;
            if (Time.deltaTime <= 0f || !session.Active || !animator.isActiveAndEnabled) return;
            bool wallFlight = Mathf.Abs(previous) == 2 && !player.BarGrip.HasValue;
            if (wallFlight) kickTime += Time.deltaTime;
            float crossing = wallFlight && transferTime > 0 ? kickTime / transferTime : 0;
            // Stabilise only the base Wall Jump take. The sampled turn must stay free.
            blend.GuardTransfer(crossing);
            blend.Apply();
            if (lastState == FrameCore.Pose.Rising)
                contact.StepOnWall(player.ActiveHang);
            if (!tallVault && lastState == FrameCore.Pose.Vault && player.MotionFrames.Current.View.EntrySpeed > 7f)
                contact.FreeVaultArm(settleVault);
            contact.ShapeSprint(lastState, player.Motion.PlanarSpeed, previous == 0 && ground.Brace <= 0 && !drivingOut);
            blend.EaseTransition(changed, transitionDuration);
            // Carry lean through rapidly chained arcs without delaying the pivot hand.
            bankPose = previous == 0 ? Mathf.MoveTowards(bankPose, ground.Bank, 10f * Time.deltaTime) : 0;
            contact.Corner(ground.Brace > 0 ? ground.Bank : bankPose, ground.Brace);
            if (pushPower > 0 && pushAge < .39f)
                contact.Drive(pushAge, pushPower);
            var poseMotion = player.Motion;
            contact.Approach((freeJump || lastState == FrameCore.Pose.Falling) && !blend.TrickInProgress &&
                grappleFlight.Reach <= 0 && previous == 0, previous == 0 && (lastState == FrameCore.Pose.Sprinting ||
                lastState == FrameCore.Pose.Running || lastState == FrameCore.Pose.Walking || lastState == FrameCore.Pose.LightLanding),
                poseMotion.VerticalSpeed);
            if (blend.LandingWeight > 0) contact.Cushion(blend.LandingWeight);
            if (landingStop) contact.Absorb(settleTime, landingSpeed);
            contact.Release(lastState == FrameCore.Pose.Walking || lastState == FrameCore.Pose.Running
                || lastState == FrameCore.Pose.Sprinting);
            bool moving = lastState == FrameCore.Pose.Running || lastState == FrameCore.Pose.Walking
                || lastState == FrameCore.Pose.Sprinting;
            bool braking = settling || lastState == FrameCore.Pose.LightStopping ||
                lastState == FrameCore.Pose.MediumStopping || lastState == FrameCore.Pose.HardStopping;
            float delay = hardStop ? .54f : landingStop ? .39f :
                lastState == FrameCore.Pose.LightStopping ? .20f : .32f;
            contact.Support(braking && settleTime < delay + .42f, moving, settleTime, delay);
            contact.TrackStride(moving, braking && hardStop, settleTime);
            if (lastState == FrameCore.Pose.Vault)
            {
                contact.PlantVaultHand(player.VaultAnchor, player.VaultTime);
                if (tallVault) contact.AssistVault(player.VaultAnchor, player.VaultTime, layers);
            }
            if (poleFlight && poleFlightAge > .87f)
            {
                float remaining = airProbe.TimeToSurface(layers);
                float open = Mathf.SmoothStep(0, 1, (poleFlightAge - .87f) / .23f);
                float target = open * Mathf.SmoothStep(0, 1, (remaining - .19f) / .25f);
                accent = Mathf.MoveTowards(accent, target, Time.deltaTime * 8);
                if (accent > 0)
                {
                    if (dive) contact.OpenDive(accent, poleSide);
                    else contact.FlightAccent(accent, poleSide);
                    MotionLabel = dive ? "OPEN DIVE" : "AIR SPLIT";
                }
                // A missed final ray should not undo the brace one frame before contact.
                gatherMiss=remaining<0 ? gatherMiss+Time.deltaTime : 0;
                float targetGather=remaining<0 && gatherMiss<.055f && gather>.65f && poseMotion.VerticalSpeed<0 ? gather : blend.PrepareWeight(remaining);
                gather=Mathf.MoveTowards(gather,targetGather,Time.deltaTime*6);
            }
            else if (grappleFlight.Recovering && poseMotion.VerticalSpeed < 0)
            {
                float target = blend.PrepareWeight(airProbe.TimeToSurface(layers));
                gather = Mathf.MoveTowards(gather, target, Time.deltaTime * 6);
            }
            else gather=Mathf.MoveTowards(gather,0,Time.deltaTime*8);
            contact.ShapeLandingStride(lastState, poseMotion,
                previous == 0 && ground.Brace <= 0 && !drivingOut,
                blend.TrickInProgress, player.SwingPhase.HasValue, poleFlight, gather);
            if(gather>0 && (poleFlight || grappleFlight.Recovering || lastState==FrameCore.Pose.Rolling || lastState==FrameCore.Pose.LightLanding))
            {
                contact.PrepareRoll(gather, grappleFlight.Recovering ? 1 : poleSide);
                MotionLabel="BRACE";
            }
            if (drivingOut)
            {
                var drive = Mathf.SmoothStep(0, 1, driveAge / .115f) *
                    (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.13f, .38f, driveAge)));
                contact.DriveOut(drive, poleSide);
                MotionLabel = "DRIVE OUT";
            }
            if (linkWall == 0 && linkAge < .52f)
            {
                float spread = Mathf.SmoothStep(0, 1, linkAge / .22f) * Mathf.SmoothStep(1, 0, (linkAge - .26f) / .26f);
                contact.FlightAccent(.72f * spread, style < 0 ? -1 : 1);
            }
            if (linkWall != 0 && linkAge < 1 && previous == 0 && lastState == FrameCore.Pose.Falling)
            {
                var toWall = Vector3.ProjectOnPlane(linkTarget - poseMotion.Position, Vector3.up);
                float lead = motions ? motions.wallReachDistance : 6.5f;
                float distance = toWall.magnitude;
                var handoff = session.Art.handoff;
                float reach = Mathf.InverseLerp(lead, Mathf.Min(lead - .01f, handoff.fullReach), distance);
                float released = Mathf.InverseLerp(handoff.reach.x, Mathf.Max(handoff.reach.x + .01f, handoff.reach.y), linkAge);
                float extend = Mathf.InverseLerp(Mathf.Min(lead, handoff.presentBoot), 0, distance);
                float strength = linkTurn <= 0 ? 1 : Mathf.SmoothStep(0, 1,
                    Mathf.InverseLerp(linkTurn * session.Art.transfer.openAt, linkTurn + handoff.wallFade, linkAge));
                contact.MeetWall(linkWall, Mathf.SmoothStep(0, 1, reach * released),
                    Mathf.SmoothStep(0, 1, extend), linkAge, strength);
            }
            if (wallFlight)
            {
                int side = previous < 0 ? -1 : 1;
                if (transferTime > 0)
                {
                    float reach = transferFlip ? session.Art.transfer.Arrival(crossing) : 1;
                    contact.CrossWall(-side, crossing, reach * (motions ? motions.transferStride : 1));
                }
                else if (barTime > 0 && blend.TrickInProgress)
                    contact.TurnToBar(side, kickTime / barTime);
            }
            if (player.BarGrip is Vector3 bar)
            {
                gripPoint = bar;
                gripWeight = Mathf.MoveTowards(gripWeight, 1, Time.deltaTime / .055f);
                pole = player.PoleHeading.HasValue;
                crossbar = player.SwingPhase.HasValue;
                if (pole)
                {
                    poleLeft = player.PoleLeft;
                    poleRight = player.PoleRight;
                    poleSide = poleRight.y > poleLeft.y ? 1 : -1;
                }
                orbitAge = player.GripAge;
                MotionLabel = pole ? (poleChoice == BlendPose.FrontAir ? "FRONT READY" : poleChoice == BlendPose.SideAir ? "SIDE READY" : "POLE") : Mathf.Abs(style) > (motions ? motions.sideThreshold : .6f) ? "ONE HAND" : "SWING";
            }
            else { orbitAge = 0; gripWeight = Mathf.MoveTowards(gripWeight, 0, Time.deltaTime / .095f); }
            var pose = player.GripPose;
            if (player.SwingPhase.HasValue)
            {
                contact.SwingPose(pose, gripPoint);
                if (shortLink && lastTouchLife == player.GripFrame.Life)
                    contact.CrossbarMotion(pose, gripPoint, orbitAge, style);
            }
            else if (!player.BarGrip.HasValue) contact.ReleaseSwing(lastState == FrameCore.Pose.Falling ? 0 : gripWeight);
            if (player.PoleHeading.HasValue)
                contact.HoldPole(poleLeft, poleRight, (float)pose.Load, orbitAge, (float)pose.Hip, (float)pose.Extension);

            else if (!pole && !crossbar && gripWeight > 0) contact.HoldBar(gripPoint, animator.transform.right, Mathf.SmoothStep(0, 1, gripWeight));
            if (!player.BarGrip.HasValue && !poleFlight && (lastState == FrameCore.Pose.Jumping || lastState == FrameCore.Pose.Falling))
                airProbe.AnticipateGrip(contact);
            blend.GripTransition(animator.transform.position, player.PoleHeading.HasValue, player.SwingPhase.HasValue, orbitAge, poleFlight,
                moving || lastState == FrameCore.Pose.Rolling || lastState == FrameCore.Pose.LightLanding,
                lastState == FrameCore.Pose.Falling, Mathf.Abs(previous)==1,
                wallFlight && barTime > 0 && blend.TrickInProgress, crossing > 0 ? kickTime : 0);
            if (pose.Residual > 0 && lastState == FrameCore.Pose.Falling && previous == 0)
            {
                bool fromPole = player.GripFrame.Bar == GripTimeline.Bar.Vertical;
                contact.FollowThrough(player.GripAge, fromPole, fromPole ? poleSide : style);
                if (!fromPole && shortLink && !blend.TrickInProgress && lastTouchLife == player.GripFrame.Life)
                    contact.CrossbarRelease(pose, player.GripAge, style);
            }
            if (player.SwingPhase.HasValue)
            {
                long life = player.GripFrame.Life;
                contact.GripCrossbar(gripPoint, gripWeight, style, life);
                if (lastTouchLife != life && orbitAge <= .14f)
                {
                    CrossbarTouch = contact.CrossbarTouch(gripPoint, style);
                    if (CrossbarTouch.HasValue) lastTouchLife = life;
                }
            }
            if (player.PoleHeading.HasValue && orbitAge < .185f)
                contact.SecurePole(poleSide > 0 ? poleRight : poleLeft, poleSide > 0, orbitAge);
            contact.ReleaseHands(player.BarGrip.HasValue, lastState == FrameCore.Pose.Falling);
            bool holdLaunch = (crossbar || grappleFlight.Active || wallFlight && (transferFlip || barTime > 0))
                && blend.TrickInProgress;
            if (moving || lastState == FrameCore.Pose.Dashing || Mathf.Abs(previous) == 1)
            {
                float lead = Vector3.Dot(leftFoot.position - rightFoot.position, animator.transform.forward);
                var stride = session.Art.follow.Sample(lead, poseMotion.PlanarSpeed);
                if (session.Hem) session.Hem.Stride = stride;
                if (session.Hair) session.Hair.Stride = stride;
            }
            contact.Grapple(player.GrappleAnchor, lastState == FrameCore.Pose.Falling, poseMotion.Velocity);
            if (grappleFlight.Reach > 0 && player.GrappleTarget is Vector3 castTarget)
                contact.PrepareCast(castTarget, grappleFlight.Reach);
            if (!freeJump && !poleFlight && !holdLaunch) blend.CaptureLaunchPose();
            if (previous == 0 && !contact.WallDriveActive && offset.sqrMagnitude < 0.000001f) { tracking = false; return; }
            Vector3 desired = Vector3.zero;
            Vector3 wallPoint = default, wallNormal = default;
            if ((previous == 1 || previous == -1) &&
                Physics.Raycast(animator.transform.position + Vector3.up * 0.55f,
                    animator.transform.right * previous, out var hit, 0.85f, layers, QueryTriggerInteraction.Ignore) &&
                hit.collider.TryGetComponent<WallTraversalSurface>(out _))
            {
                wallPoint = hit.point;
                wallNormal = hit.normal;
                if (session.Hem) session.Hem.ObserveWall(wallPoint, wallNormal);
                float nearest = Mathf.Min(Vector3.Dot(leftFoot.position - hit.point, hit.normal),
                    Vector3.Dot(rightFoot.position - hit.point, hit.normal));
                // Smooth in character space, so the vertical arc and the wall's curvature stay intact.
                var local = hips.position - animator.transform.position;
                float height = local.y;
                filteredHeight = tracking ? Mathf.Lerp(filteredHeight, height, 1f - Mathf.Exp(-12f * Time.deltaTime)) : height;
                tracking = true;
                float clearance = Vector3.Dot(hips.position - hit.point, hit.normal);
                float shift = Mathf.Max(session.Art.wall.hipDistance - clearance, 0.035f - nearest);
                desired = hit.normal * Mathf.Clamp(shift, 0f, 0.28f);
                float vertical = Mathf.Clamp(filteredHeight - height, -0.09f, 0.09f);
                offset.y = desired.y = vertical;
            }
            else tracking = false;
            float response = tracking ? 36f : 18f;
            offset = Vector3.Lerp(offset, desired, 1f - Mathf.Exp(-response * Time.deltaTime));
            if (offset.sqrMagnitude > 0.000001f) hips.position += offset;
            contact.WallDrive(previous, Time.deltaTime,
                lastState == FrameCore.Pose.Falling && !blend.TrickInProgress && !player.BarGrip.HasValue,
                wallPoint, wallNormal, wallFlight && (transferTime > 0 || barTime > 0 && blend.TrickInProgress));
        }

        public void ResetSecondaryMotion()
        {
            if (session.Hem) session.Hem.ClearPose();
            if (session.Hair) session.Hair.ClearPose();
        }

        public void Toggle()
        {
            CrossbarTouch = null;
            lastTouchLife = player.GripFrame.Life;
            drivingOut = poleFlight = wasAiming = false;
            wasSwinging = crossbar = pole = shortLink = false;
            gather=gatherMiss=0;
            gripWeight = style = orbitAge = 0;
            linkAge = 1;
            linkTurn = 0;
            crossingUntil = 0;
            kickTime = transferTime = barTime = 0;
            transferFlip = false;
            grappleFlight = default;
            linkWall = 0;
            pushPower = bankPose = 0;
            settling = hardStop = landingStop = false;
            settleTime = 0;
            ground.CancelTurn();
            contact.Reset();
            blend.Reset();
            blend.EaseTransition(false, 0);
            offset = Vector3.zero;
            tracking = false;
            lastState = FrameCore.Pose.Other;
            previous = 0;
            session.Toggle();
        }

        public void Dispose() => session.Dispose();
    }
}
