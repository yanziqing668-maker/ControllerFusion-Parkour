using ControllerFusion.AirCore;
using ControllerFusion.PoseCore;
using Animancer;
using UnityEngine;

namespace ControllerFusion.Samples
{
    internal enum BlendPose { None, WalkStart, JogStart, Land, Idle, ArcLeft, ArcRight, PivotLeft, PivotRight, Slide, Rise, LandingIdle, SprintLand, FrontAir, SideAir, Layout, SideTwist, ExitLeft, ExitRight, HangSwing }

    // Sample one-shots on a transform-only copy. The visible Animator remains the only
    // source of controller events, root motion, MatchTarget and wall contact callbacks.
    internal sealed class GroundBlend
    {
        private readonly AnimancerComponent mixer;
        readonly MotionSet library;
        readonly MotionArt art;
        private readonly AnimationClip[] clips = new AnimationClip[(int)BlendPose.HangSwing + 1];
        private readonly FlowProfile.Transition[] settings = new FlowProfile.Transition[(int)BlendPose.HangSwing + 1];
        private FlowProfile.Transition current;
        private readonly Transform[] live, sampled;
        private readonly Quaternion[] lastPose;
        private readonly Quaternion[] launchPose;
        private bool hasLaunchPose;
        private bool trickLanding;
        private float landingRamp;
        private float landingMix => trickLanding ? Mathf.SmoothStep(0, 1, landingRamp / .115f) : 1;
        private bool hasPose;
        private float transitionAge, transitionDuration;
        private readonly Markers handoff = new Markers(new[] { new Marker(1, 1, Policy.Live) });
        private readonly Cue[] cues = new Cue[1];
        private long playId;
        private float elapsed, attack, releaseAt, releaseDuration, peak;
        private bool releasing, landing, idle, sliding, rising;
        private readonly Transform root;
        private readonly float ankleHeight;
        internal float LandingWeight => landing && peak > 0 ? Mathf.Clamp01(Weight / peak) * landingMix : 0;
        internal float Weight { get; private set; }

        internal GroundBlend(Animator animator, AnimancerComponent mixer, FlowProfile profile, MotionSet set,
            MotionArt art, System.Func<AnimationClip, bool, AnimationClip> copy)
        {
            this.art = art;
            library = set;
            root = animator.transform;
            ankleHeight = (animator.leftFeetBottomHeight + animator.rightFeetBottomHeight) * .5f;
            this.mixer = mixer;
            palette=MotionSet.Resolve(library ? library.landing : null,"LandingPalette");
            if (palette) palette.ResetSession();
            foreach (var t in profile.transitions)
            {
                var slot=library ? library.Find("Pose/"+t.action) : null;
                if(slot && slot.Valid) continue;
                settings[(int)t.action] = t;
                clips[(int)t.action] = copy(t.clip, t.stripTurn);
            }
            if(library)
                for(var pose=BlendPose.WalkStart;pose<=BlendPose.HangSwing;pose++)
                {
                    var slot=library.Find("Pose/"+pose);
                    if(!slot || !slot.Valid) continue;
                    settings[(int)pose]=slot.Build(pose);
                    if(pose==BlendPose.Rise) configuredRiseEnd=slot.endTime;
                    var clock=slot.Clock();
                    if(clock!=null)
                    {
                        if(pose==BlendPose.FrontAir)frontClock=clock;
                        if(pose==BlendPose.SideAir)sideClock=clock;
                        if(pose==BlendPose.Layout)layoutClock=clock;
                        if(pose==BlendPose.SideTwist)twistClock=clock;
                    }
                    clips[(int)pose]=slot.clip;
                }
            live = new Transform[(int)HumanBodyBones.LastBone];
            sampled = new Transform[live.Length];
            lastPose = new Quaternion[live.Length];
            launchPose = new Quaternion[live.Length];
            for (int i = 0; i < live.Length; i++)
            {
                live[i] = animator.GetBoneTransform((HumanBodyBones)i);
                sampled[i] = mixer.Animator.GetBoneTransform((HumanBodyBones)i);
            }
        }

        private bool Airborne { get; set; }
        private AnimancerState airState, riseState;
        private float riseEnd, configuredRiseEnd=-1;
        private float airTime;
        private float turnBudget;
        private bool barTempo;
        private AnimancerState grapplePose;
        // Blender source markers at 30 fps, zero based. Only the aerial section
        // belongs in flight. The remaining frames are authored ground recovery.
        private readonly AirClock frontClock = new AirClock(AirCurve.Front);
        private readonly AirClock sideClock = new AirClock(AirCurve.Side);
        // Source 30 Hz frames sampled on the imported B / C skeletons.
        // Unfold before the ground controller replaces the aerial layer.
        private static AirClock Retimed(params AirMarker[] keys)
        {
            if (!AirCurve.TryCreate(keys, out var curve)) throw new System.ArgumentException(nameof(keys));
            return new AirClock(curve);
        }
        private readonly AirClock layoutClock = Retimed(new AirMarker(0, 0, 30),
            new AirMarker(.37f, 14, 35), new AirMarker(.72f, 23, 18), new AirMarker(.94f, 26, 0));
        private readonly AirClock twistClock = Retimed(new AirMarker(0, 0, 27),
            new AirMarker(.38f, 11, 25), new AirMarker(.72f, 20, 19), new AirMarker(.94f, 23, 0));
        private AirClock airClock;

        // Animancer crossfades the sampled clips. The envelope controls their
        // combined contribution relative to the live locomotion skeleton.
        private sealed class Envelope : IClockView
        {
            public long Life { get; private set; }
            public float Attack { get; private set; }
            public float Release { get; private set; }
            public float Phase { get; private set; }
            public bool Finished => Release >= 1;
            private readonly PoseCore.Mixer layers = new PoseCore.Mixer(8);

            public void Begin(BlendPose slot, float peak, bool fresh)
            {
                if (fresh) layers.Reset(1, ++Life);
                Attack = Release = Phase = 0;
                Life++;
                if (!layers.Begin(Life, Life, (int)slot + 2, peak))
                {
                    // Keep a single outgoing voice if rapid interruptions fill the slots.
                    float prior = 1 - layers[0].Weight;
                    layers.Reset(1, ++Life);
                    if (prior > 0)
                    {
                        Life++;
                        layers.Begin(Life, Life, 2, prior);
                        Attack = 1;
                        layers.Apply(this);
                        Attack = 0;
                    }
                    Life++;
                    layers.Begin(Life, Life, (int)slot + 2, peak);
                }
            }

            public float Sample(bool leaving, float ease, float phase)
            {
                Phase = phase;
                if (leaving) Release = Mathf.Max(Release, Mathf.Clamp01(ease));
                else Attack = Mathf.Max(Attack, Mathf.Clamp01(ease));
                layers.Apply(this);
                return Mathf.Clamp01(1 - layers[0].Weight);
            }
        }
        private readonly Envelope envelope = new Envelope();
        internal bool TrickInProgress => Airborne && !releasing;

        internal bool Bound(BlendPose pose)=>clips[(int)pose];
        internal void RegisterAir(BlendPose slot, AnimationClip clip)
        {
            if (!clip) return;
            clips[(int)slot] = clip;
            settings[(int)slot] = new FlowProfile.Transition
            {
                action = slot, clip = clip, fadeIn = .15f, fadeOut = .17f, interrupt = .11f,
                releaseAt = .97f, weight = 1, rate = 0
            };
        }

        internal void RegisterHang(AnimationClip clip)
        {
            clips[(int)BlendPose.HangSwing] = clip;
            settings[(int)BlendPose.HangSwing] = new FlowProfile.Transition
            {
                action = BlendPose.HangSwing, clip = clip, fadeIn = .14f, fadeOut = .12f,
                interrupt = .13f, releaseAt = float.PositiveInfinity, weight = 1, rate = 1
            };
        }

        internal void RegisterExit(BlendPose slot, AnimationClip clip)
        {
            if (!clip) return;
            clips[(int)slot] = clip;
            settings[(int)slot] = new FlowProfile.Transition
            {
                action = slot, clip = clip, fadeIn = .09f, fadeOut = .15f, interrupt = .09f,
                releaseAt = Mathf.Min(.29f, clip.length * .72f), weight = .88f, rate = 1
            };
        }

        internal bool StartWallRoll()
        {
            if (!StartAir(BlendPose.FrontAir)) return false;
            releaseAt = library ? library.wallRelease : .66f;
            releaseDuration = library ? library.wallFade : .18f;
            return true;
        }

        // Use the hanging layer for the cable too. The sampled swing follows
        // the line angle instead of looping when the player hangs for longer.
        internal void Swing(Vector3 towardAnchor, bool entering)
        {
            if (entering)
            {
                var clip = art.grapple.swing;
                Play(BlendPose.HangSwing, swing: clip && clip.humanMotion ? clip : null);
            }
            if (grapplePose == null) return;
            float forward = Vector3.Dot(towardAnchor.normalized, root.forward);
            float phase = Mathf.InverseLerp(.9f, -.65f, forward);
            grapplePose.MoveTime(phase * grapplePose.Length, false);
        }

        internal bool StartAir(BlendPose slot, float secondsToBar = 0, float turnSeconds = 0)
        {
            if (!clips[(int)slot] || settings[(int)slot] == null || settings[(int)slot].weight <= 0)
                return false;
            Play(slot);
            // Bar catches use the authored tempo and leave room for hand IK.
            // Timed turns release on their own deadline. Both use the bounded AirClock.
            barTempo = secondsToBar > 0;
            if (barTempo)
                turnBudget = Mathf.Max(.42f, secondsToBar - (library ? library.barReachLead : .125f));
            else if (turnSeconds > 0)
                releaseAt = turnBudget = turnSeconds;
            return true;
        }

        readonly LandingPalette palette;
        int pendingCell=-1;
        internal void ClearLanding() => pendingCell=-1;
        internal void PrepareLanding(Vector3 velocity,bool moving)
        {
            pendingCell = palette && palette.active ? palette.Contact(velocity,moving) : -1;
        }
        internal void PlayLanding(BlendPose fallback)
        {
            int cell=pendingCell;
            pendingCell=-1;
            var action=palette && palette.active ? palette.Cell(cell) : null;
            if(!action || !action.Valid) { Play(fallback); return; }
            var data=action.Settings();
            Play(fallback,1,data,action.transition);
            palette.Played(cell);
        }

        internal void Play(BlendPose slot, float duration = 1, FlowProfile.Transition custom=null, ClipTransition transition=null, AnimationClip swing=null)
        {
            if (settings[(int)slot] == null) { Reset(); return; }
            bool fromTrick = Airborne && Weight > 0;
            current = custom ?? settings[(int)slot];
            float fade = Mathf.Max(.01f, current.fadeIn);
            Airborne = slot is BlendPose.FrontAir or BlendPose.SideAir or BlendPose.Layout or BlendPose.SideTwist;
            rising = slot == BlendPose.Rise;
            sliding = slot == BlendPose.Slide || slot == BlendPose.Rise;
            landing = slot == BlendPose.Land || slot == BlendPose.SprintLand;
            trickLanding = fromTrick && landing;
            landingRamp = 0;
            if (trickLanding) fade = Mathf.Max(.155f, fade);
            idle = slot == BlendPose.Idle || slot == BlendPose.LandingIdle;
            var clip = swing ? swing : transition?.Clip ?? clips[(int)slot];
            if (!clip || current.weight <= 0) { Reset(); return; }
            var restore = OptionalWarning.DynamicAnimation.DisableTemporarily();
            try
            {
                var state = transition != null ? mixer.Play(transition, fade, FadeMode.FromStart) : Weight > 0 ? mixer.Play(clip, fade) : mixer.Play(clip);
                state.FadeGroup?.SetEasing(Easing.Sine.InOut);
                grapplePose = swing ? state : null;
                airState = Airborne ? state : null;
                airTime = 0;
                turnBudget = 0;
                airClock = slot switch
                {
                    BlendPose.FrontAir => frontClock, BlendPose.Layout => layoutClock,
                    BlendPose.SideTwist => twistClock, _ => sideClock
                };
                if (Airborne) airClock.Reset();
                if (transition == null) state.Time = current.offset;
                // This take stands up at source frame 24, then dives a second time.
                // Only use the first press. A replacement clip keeps its own range.
                riseState = rising ? state : null;
                float end = configuredRiseEnd<0 && current.clip.name.Contains("Wall_Climb_Exit_Run") ? .8f : configuredRiseEnd;
                riseEnd = rising && end>0 ? Mathf.Clamp(end,current.offset,clip.length) : clip.length;
                state.Speed = rising || Airborne || swing ? 0 : sliding ? (clip.length - current.offset) / duration : current.rate;
            }
            finally { restore.Enable(); }
            peak = swing ? current.weight * art.grapple.swingWeight : current.weight;
            envelope.Begin(slot, peak, Weight <= 0);
            elapsed = 0;
            attack = fade;
            handoff.Begin(++playId, false);
            releaseAt = sliding ? float.PositiveInfinity : current.releaseAt;
            releaseDuration = current.fadeOut;
            releasing = false;
        }

        internal void Tick(bool moving, bool resting, bool low, bool inFlight, float riseProgress, bool hanging)
        {
            if (attack <= 0) return;
            if (trickLanding) landingRamp += Time.deltaTime;
            bool interrupt = current.action == BlendPose.HangSwing ? !hanging : current.action is BlendPose.ExitLeft or BlendPose.ExitRight ? !inFlight : Airborne ? !inFlight : sliding ? !low : idle ? !resting : !moving;
            bool due = false;
            if (!releasing && !interrupt && !float.IsInfinity(releaseAt))
            {
                double phase = releaseAt <= 0 ? 1 : Mathf.Clamp01(elapsed / releaseAt);
                var status = handoff.Step(playId, phase, Move.Advance, cues, out int count);
                due = status == Delivery.Ok ? count > 0 : elapsed >= releaseAt;
            }
            if (!releasing && (interrupt || due))
            {
                elapsed = 0;
                releasing = true;
                if (interrupt) releaseDuration = current.interrupt;
            }
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(.01f, releasing ? releaseDuration : attack));
            Weight = envelope.Sample(releasing, current.ease.Evaluate(t), t);
            if (releasing && elapsed >= releaseDuration)
            {
                // The grip-to-flight carry outlives the sampled hanging layer.
                // Only a session reset should discard the last visible pose.
                attack = Weight = 0;
                Airborne = false;
                hasLaunchPose = false;
                return;
            }
            // The contact solver and visible pose use the same swept Motor phase.
            if (rising && !releasing && riseState != null)
                riseState.MoveTime(Mathf.Lerp(current.offset, riseEnd, riseProgress), false);
            if (Airborne && airState != null)
            {
                float? eta = null;
                if (turnBudget > 0)
                {
                    // Ease off on departure and accelerate through the inverted pose.
                    // Feed the existing source-limited clock, never skip to a frame.
                    var curve = art.flight.tempo;
                    float tempo = barTempo && curve.length > 1 ? curve.Evaluate(Mathf.Clamp01(airTime / turnBudget)) : 1;
                    eta = Mathf.Max(0, turnBudget - airTime) / Mathf.Clamp(tempo, .4f, 2);
                }
                airTime += Time.deltaTime;
                float localTime=(float)airClock.Advance(Time.deltaTime,eta) / 30f;
                airState.MoveTime(Mathf.Min(current.clip.length,current.offset+localTime*(current.rate>0 ? current.rate : 1)),false);
            }
            mixer.Evaluate(Time.deltaTime);
        }

        // Filter the moving pose rather than holding a frozen outgoing frame. Repeated
        // interrupts start with the last displayed rotations. IK runs after this pass.
        internal void EaseTransition(bool changed, float duration)
        {
            if (TrickInProgress || duration <= 0) { hasPose = false; transitionDuration = 0; return; }
            if (changed && hasPose) { transitionAge = 0; transitionDuration = duration; }
            float progress = transitionDuration > 0 ? transitionAge / transitionDuration : 1;
            float carry = Mathf.Exp(-Time.deltaTime / .044f) * Mathf.SmoothStep(1, 0, progress);
            for (int i = 0; i < live.Length; i++)
            {
                var bone = live[i];
                if (!bone) continue;
                // Preserve legs and feet after native foot IK and leave fingers alone.
                if (i != (int)HumanBodyBones.Spine && i != (int)HumanBodyBones.Chest &&
                    i != (int)HumanBodyBones.UpperChest && (i < (int)HumanBodyBones.Neck ||
                    i > (int)HumanBodyBones.RightLowerArm)) continue;
                if (carry > 0 && hasPose)
                    bone.localRotation = Quaternion.Slerp(bone.localRotation, lastPose[i], carry);
                lastPose[i] = bone.localRotation;
            }
            transitionAge += Time.deltaTime;
            hasPose = true;
        }

        readonly Quaternion[] transferSource = new Quaternion[(int)HumanBodyBones.LastBone];
        Vector3 transferHip;
        bool transferValid, pastTake;

        // A long crossing can outlive the authored Wall Jump take. Detect its
        // discontinuity on the raw pelvis, before adding the changing reach and stride.
        internal void GuardTransfer(float progress)
        {
            if (progress <= 0) { transferValid = pastTake = false; return; }
            var hip = live[(int)HumanBodyBones.Hips];
            if (transferValid && progress > .5f && !pastTake)
                pastTake = Quaternion.Angle(hip.localRotation, transferSource[(int)HumanBodyBones.Hips]) > 65f ||
                    (hip.localPosition - transferHip).sqrMagnitude > .15f * .15f;
            if (pastTake) hip.localPosition = transferHip;
            else transferHip = hip.localPosition;
            for (int i = 0; i < live.Length; ++i)
            {
                var bone = live[i];
                if (!bone) continue;
                if (pastTake) bone.localRotation = transferSource[i];
                else transferSource[i] = bone.localRotation;
            }
            transferValid = true;
        }

        readonly Quaternion[] entryPose = new Quaternion[(int)HumanBodyBones.LastBone];
        bool entryValid;

        Vector3 entryOffset;
        float carryAge, carryDuration;
        bool onPole, onBar, inPoleFlight, capturedBarPose;
        Quaternion displayedHip;
        float wallAge=1;
        bool wasWall;
        private float WallBlend => library ? library.wallBlend : .145f;
        internal float PrepareWeight(float seconds)
        {
            if(seconds<0)return 0;
            return Mathf.SmoothStep(0,1,1-seconds/(library ? library.gatherTime : .245f))
                * (library ? library.gatherWeight : .85f);
        }

        // Motor yaw may change instantly at either end of the orbit. Carry the displayed
        // hips in world axes relative to the moving root, and all other joints in local space.
        internal void GripTransition(Vector3 root, bool attached, bool horizontal, float age, bool flight, bool landing,
            bool airborne, bool wall, bool openingToBar, float transferAge)
        {
            wallAge = wall && !wasWall ? 0 : wallAge+Time.deltaTime;
            wasWall=wall;
            if (attached || horizontal) carryDuration = 0;
            else if (((onPole || onBar) && airborne) || (inPoleFlight && landing))
            {
                carryAge = 0;
                // GripCrossbar runs after this pass. Start the release from the arms
                // captured after hand IK, keeping the original pelvis and leg tracks.
                if (onBar && airborne && capturedBarPose)
                {
                    const int first = (int)HumanBodyBones.LeftUpperArm;
                    const int count = (int)HumanBodyBones.RightHand - first + 1;
                    System.Array.Copy(launchPose, first, entryPose, first, count);
                }
                // A relay has only six frames before wall contact. High bar exits need
                // longer to unwind the nearly horizontal pelvis without a position snap.
                carryDuration = library ? (onBar ? library.barOut : flight ? library.poleOut : library.recover)
                    : onBar ? .17f : flight ? .145f : .105f;
            }
            else if (!airborne && !landing) carryDuration = 0;
            onPole = attached;
            onBar = horizontal;
            capturedBarPose = false;
            inPoleFlight = flight;
            carryAge += Time.deltaTime;
            float entryDuration = library ? (horizontal ? library.barIn : library.poleIn) : horizontal ? .105f : .155f;
            bool entering = (attached || horizontal) && age < entryDuration;
            bool mixing = entryValid && (entering || carryAge < carryDuration);
            float phase = mixing ? Mathf.Clamp01(entering ? age / entryDuration : carryAge / carryDuration) : 1;
            var shape = library ? (entering ? library.catchEase : library.releaseEase) : null;
            float t = !mixing ? 1 : shape != null && shape.length>=2 ? Mathf.Clamp01(shape.Evaluate(phase)) : Mathf.SmoothStep(0,1,phase);
            var hips = live[(int)HumanBodyBones.Hips];
            // Follow the moving pose on entry instead of holding the pre-catch frame.
            if (entering) t = 1 - (1 - t) * Mathf.Exp(-Time.deltaTime / .052f);
            // One pose history for legs and torso, sampled after the directional reach.
            var timing = art.handoff;
            float phaseOnWall = transferAge > 0 ? transferAge / timing.pushOff : wall ? wallAge / WallBlend : 1;
            float wallCarry = entryValid && phaseOnWall < 1
                ? Mathf.Exp(-Time.deltaTime / timing.wallResponse) * Mathf.SmoothStep(1, 0, phaseOnWall) : 0;
            if (mixing) hips.position = root + Vector3.Lerp(entryOffset, hips.position - root, t);
            if (wallCarry > 0) hips.position = root + Vector3.Lerp(hips.position - root, entryOffset, wallCarry);
            if (!mixing || entering) entryOffset = hips.position - root;
            for (int i = 0; i < live.Length; i++)
            {
                var bone = live[i];
                if (!bone) continue;
                bool pelvis = bone == hips;
                var q = pelvis ? bone.rotation : bone.localRotation;
                if (mixing)
                {
                    q = Quaternion.Slerp(entryPose[i], q, t);
                    if (pelvis) bone.rotation = q;
                    else bone.localRotation = q;
                }
                // Keep the turn continuous through contact. Hand IK still owns the final grip.
                if(pelvis)
                {
                    if(entryValid && (attached || horizontal) && age<entryDuration+.12f)
                    {
                        float limit=(library ? library.catchDegrees : 810f)*Time.deltaTime;
                        float unlock=Mathf.SmoothStep(0,1,(age-entryDuration)/.12f);
                        q=Quaternion.Slerp(Quaternion.RotateTowards(displayedHip,q,limit),q,unlock);
                    }
                    if (wallCarry > 0) q = Quaternion.Slerp(q, displayedHip, wallCarry);
                    displayedHip=bone.rotation=q;
                }
                else if (wallCarry > 0 && (i <= (int)HumanBodyBones.RightHand || i == (int)HumanBodyBones.UpperChest))
                {
                    bone.localRotation = q = Quaternion.Slerp(q, entryPose[i], wallCarry);
                }
                else if (openingToBar && entryValid && i >= (int)HumanBodyBones.LeftUpperArm &&
                         i <= (int)HumanBodyBones.RightLowerArm)
                {
                    bone.localRotation = q = Quaternion.RotateTowards(entryPose[i], q, art.flight.armRate * Time.deltaTime);
                }
                if (!mixing || entering) entryPose[i] = q;
            }
            entryValid = true;
        }

        internal void CaptureLaunchPose()
        {
            for (int i = 0; i < live.Length; i++)
                if (live[i]) launchPose[i] = live[i].localRotation;
            hasLaunchPose = true;
            capturedBarPose = onBar;
        }

        internal void Apply()
        {
            if (Weight <= 0) return;
            for (int i = 0; i < live.Length; i++)
            {
                if (!live[i] || !sampled[i]) continue;
                // Crossfade from the displayed stride, never through an intermediate
                // base jump. Keep the rotating torso and limbs on the same clock.
                var source = Airborne && !releasing && hasLaunchPose ? launchPose[i] : live[i].localRotation;
                var result = Quaternion.Slerp(source, sampled[i].localRotation, Weight);
                if (Airborne && (current.action == BlendPose.SideAir || current.action == BlendPose.SideTwist) && airTime > .38f && airTime > Time.deltaTime)
                {
                    // Smooth the scissor reversal as a whole pose, without pinning either foot.
                    result = Quaternion.Slerp(lastPose[i], result, 1 - Mathf.Exp(-Time.deltaTime / .036f));
                }
                if (Airborne) lastPose[i] = result;
                live[i].localRotation = result;
            }
            // Limit compression to avoid baking the landing trajectory into the motor arc.
            var hips = live[(int)HumanBodyBones.Hips];
            var delta = sampled[(int)HumanBodyBones.Hips].localPosition - hips.localPosition;
            // The wall step already has a swept motor trajectory. Sample only joint rotations.
            if (!rising && !Airborne && current.action != BlendPose.HangSwing) hips.localPosition += Vector3.ClampMagnitude(delta, sliding ? .85f : .19f) * (Weight * landingMix);
            if (landing && peak > 0)
            {
                // Bring the lower foot back to its stance plane as the tucked landing
                // unwinds. The root stays under Motor control even during interruption.
                float lower = Mathf.Min(live[(int)HumanBodyBones.LeftFoot].position.y,
                    live[(int)HumanBodyBones.RightFoot].position.y);
                float gap = lower - root.position.y - Mathf.Max(.13f, ankleHeight);
                hips.position -= Vector3.up * (Mathf.Clamp(gap, 0, .045f) * LandingWeight);
            }
        }

        internal void Reset()
        {
            transferValid = pastTake = false;
            grapplePose = null;
            turnBudget = 0;
            wasWall = false;
            wallAge = 1;
            hasLaunchPose = capturedBarPose = false;
            entryValid = onPole = onBar = inPoleFlight = false;
            carryDuration = attack = Weight = 0;
            Airborne = false;
        }
    }
}
