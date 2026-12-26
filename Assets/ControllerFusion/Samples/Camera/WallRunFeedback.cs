using Cinemachine;
using UnityEngine;

namespace ControllerFusion.Samples
{
    // Added only to the Parkour preview. The motor and camera input keep their normal ownership.
    [DefaultExecutionOrder(30)]
    public sealed class WallRunFeedback : MonoBehaviour
    {
        private static readonly int Action = Animator.StringToHash("WallAction");
        private ControllerFusionPlayer player;
        private Animator animator;
        private CinemachineVirtualCamera rig;
        private CinemachineFramingTransposer framing;
        private float originalDepthDamping, originalVerticalDamping, slideDrop;
        private SkylineClearance shot;
        private float pitch, pitchRate, lowPass, departure=1, departureSide, gripSide;
        private float previousPush;
        private float lowExit=1;
        private bool fromPole;
        private bool wasGrip, wasWall, wasAir, grappleFlight;
        private Vector3 lastRoot;
        private Transform lastFollow;
        private Vector3 lastFollowPosition;
        private void ClearShot()
        {
            flow = default;
            previousPush=pitch=pitchRate=lowPass=departureSide=gripSide=0;
            lowExit=departure=1;
            wasGrip=wasWall=wasAir=false;
            if(shot)shot.Pitch=shot.LowPass=0;
        }
        private Vector3 baseOffset;
        private float baseFov, baseRoll;
        private float lead, bend;
        private Vector3 previousHeading;
        internal MotionSet Settings { get; private set; }

        public static WallRunFeedback Attach(ControllerFusionPlayer player, MotionSet settings)
        {
            var lens = player.gameObject.AddComponent<WallRunFeedback>();
            lens.Settings = settings;
            return lens;
        }
        private MotionSet curves => Settings;
        private float bankVelocity, fovVelocity;
        private float centerX, centerY, horizontalVelocity, verticalVelocity;
        internal readonly CircuitFeedback Track = new CircuitFeedback();
        public bool DynamicLens { get => Track.DynamicLens; set => Track.DynamicLens = value; }

        private void Awake()
        {
            animator = GetComponent<Animator>();
            player = GetComponent<ControllerFusionPlayer>();
            if (player.CameraRig) rig = player.CameraRig.GetComponent<CinemachineVirtualCamera>();
            if (!rig) return;
            baseFov = rig.m_Lens.FieldOfView;
            baseRoll = rig.m_Lens.Dutch;
            framing = rig.GetCinemachineComponent<CinemachineFramingTransposer>();
            if (framing)
            {
                originalVerticalDamping=framing.m_YDamping;
                originalDepthDamping = framing.m_ZDamping;
                baseOffset = framing.m_TrackedObjectOffset;
                centerX = framing.m_ScreenX;
                centerY = framing.m_ScreenY;
            }
            if (player.CameraRig is CinemachineFusionCameraRig sample) sample.FrameParkourPreview();
        }

        private void OnEnable()
        {
            lastFollow = null;
            if (framing) framing.m_ZDamping = Mathf.Min(originalDepthDamping, 0.48f);
        }

        private void LateUpdate()
        {
            // The interpolated Rigidbody can publish a restart one frame after AlignPracticeView.
            // Move Cinemachine's damping history with the rendered target before Brain (100).
            var follow = rig ? rig.Follow : null;
            if (follow)
            {
                var position = follow.position;
                var delta = position - lastFollowPosition;
                if (lastFollow == follow && delta.sqrMagnitude > 100f && rig.PreviousStateIsValid)
                    rig.OnTargetObjectWarped(follow, delta);
                lastFollowPosition = position;
            }
            lastFollow = follow;
        }

        private void Update()
        {
            int action = animator.GetInteger(Action);
            var motion = player.Motion;
            float speed = motion.PlanarSpeed;
            float rush = Mathf.InverseLerp(5f, 8.5f, speed);
            float blend = 1f - Mathf.Exp(-9f * Time.deltaTime);
            if (!rig) return;
            // A kick adds lateral velocity. Keep a single lens target across the crossing.
            float bank = DynamicLens && Mathf.Abs(action) == 1 ? -action * 1.6f : 0f;
            float widen = !DynamicLens ? 0f : action != 0 ? 3f : 5f * rush;
            float x = centerX, y = centerY, drop=0, push=0;
            bool underBeam = false;
            float tilt=0, low=0, depth=.48f, vertical=originalVerticalDamping;
            if(Track.Active && !shot)shot=rig.GetComponent<SkylineClearance>();
            if((motion.Position-lastRoot).sqrMagnitude>100)ClearShot();
            lastRoot=motion.Position;
            if (Track.Active && DynamicLens)
            {
                // Screen-space composition never changes the player's movement heading.
                float pace = Mathf.InverseLerp(3, 10, Track.Speed);
                float flight = Mathf.InverseLerp(10, 15, Track.Speed);
                // Frame the projected travel path without rotating the input camera.
                Vector3 planar = Vector3.ProjectOnPlane(motion.Velocity, Vector3.up);
                Vector3 heading = planar.normalized;
                bool follow = !Track.Gripping && planar.sqrMagnitude > 16;
                float turn = follow && Vector3.Dot(previousHeading,heading) > .87f
                    ? Vector3.Cross(previousHeading,heading).y / Mathf.Max(.001f,Time.deltaTime) : 0;
                previousHeading = follow ? heading : Vector3.zero;
                bend = Mathf.Lerp(bend,Mathf.Clamp(turn,-1,1),blend);
                float lateral = follow ? Vector3.Dot(heading,rig.transform.right) : 0;
                lead = Mathf.Lerp(lead,Mathf.Clamp(lateral + .32f*bend,-1,1),blend);
                x -= .092f * lead * pace;
                widen = 6f * pace + 5f * flight + 4f * Track.Burst - 2f * Track.Landing;
                if(curves)
                {
                    widen=Mathf.Clamp(curves.speedView.Evaluate(Track.Speed)
                        + curves.launchView.Evaluate(1-Track.Burst)
                        - curves.impactView.Evaluate(1-Track.Landing),-4,17);
                }
                if (Track.Gripping) widen = curves ? curves.gripView : 2.6f;
                if (Track.Sliding && Track.Slide)
                {
                    underBeam = true;
                    var slide=Track.Slide;
                    float t=Track.SlidePhase;
                    push=Mathf.Clamp(slide.push.Evaluate(t),0,3);
                    widen+=Mathf.Clamp(slide.fov.Evaluate(t),-3,8);
                    x-=Mathf.Clamp(slide.shoulder.Evaluate(t),-.15f,.15f);
                    drop=Mathf.Clamp(slide.drop.Evaluate(t),0,.85f);
                }
                if (Mathf.Abs(action) == 1)
                {
                    x += action * .064f;
                    bank = -action * (curves ? curves.wallBank : 3.4f);
                }
                bank -= curves ? Mathf.Sign(bend)*curves.curveBank.Evaluate(Mathf.Abs(bend)) : 1.65f * bend;
                y += .065f * pace + (Track.Sliding ? .035f : 0)
                    - .085f * Mathf.InverseLerp(2, 10, -motion.VerticalSpeed);
                if (Track.Gripping) y = centerY + .015f;
                if(curves)
                {
                    var state=player.CurrentPose;
                    bool pole=player.PoleHeading.HasValue;
                    bool wall=Mathf.Abs(action)==1;
                    bool air=state is MotionPose.Jumping or MotionPose.Falling or MotionPose.Grappling;
                    bool climb=state==MotionPose.Hanging || state==MotionPose.Vault;
                    bool roll=state==MotionPose.Rolling;
                    float mix=curves.shotMix;
                    if(air && !wasAir && (wasGrip || wasWall))departure=0;
                    if(!air)departure=1;
                    float descent=air ? Mathf.InverseLerp(1,10,-motion.VerticalSpeed) : 0;
                    float lift=air ? Mathf.InverseLerp(1,9,motion.VerticalSpeed) : 0;
                    float bias=0, approach=pace*.38f;
                    tilt=2.5f*pace;
                    if(wall)
                    {
                        departureSide=action;
                        fromPole=false;
                        approach=curves.wallPush;
                        x+=action*.066f*mix;
                        bank-=action*2.1f*mix;
                        tilt=4.5f;
                        bias=-.022f;
                    }
                    else if(Track.Gripping)
                    {
                        if(!wasGrip)gripSide=pole && player.PoleRight.y>player.PoleLeft.y ? 1 : -1;
                        departureSide=pole ? gripSide : 0;
                        fromPole=pole;
                        approach=curves.barPush*(pole ? .73f : 1);
                        x+=mix*gripSide*(pole ? .116f : .037f);
                        bank+=mix*gripSide*(pole?2.8f:.8f);
                        tilt=pole?6:-3;
                        bias=.014f;
                    }
                    else if(air)
                    {
                        float t=Mathf.Clamp01(departure/.54f);
                        float ease=1-Mathf.SmoothStep(0,1,t);
                        approach=(t<1 ? curves.travelPush.Evaluate(t) : 0)+.27f;
                        tilt=2-6*lift+descent*curves.descentPitch;
                        bias=-.045f*descent+.024f*lift;
                        x+=mix*departureSide*.082f*ease;
                        bank+=mix*departureSide*(fromPole ? 2.4f : -2.4f)*ease;
                        departure+=Time.deltaTime;
                    }
                    else if(climb)
                    {
                        approach=curves.climbPush;
                        x-=.084f*mix;
                        tilt=-4;
                        bias=.085f;
                    }
                    else if(Track.Sliding)
                    {
                        approach=0;
                        low=Mathf.Clamp01(drop*2.6f)*mix;
                        bank-=2.4f*mix*low;
                        x-=.044f*low;
                        tilt=0;
                    }
                    else if(roll || Track.Landing>0)
                    {
                        approach=(roll ? .86f : .35f)+.36f*Track.Landing;
                        tilt=5+4*Track.Landing;
                        drop=.28f*mix*(roll?1:Track.Landing);
                        x-=.052f*mix;
                        bias=-.035f;
                    }
                    // The runner clears the overhead before the trailing camera. Bridge the
                    // gap without a second zoom when the collision solver releases the beam.
                    if(Track.Sliding && Track.SlidePhase>.35f)lowExit=0;
                    else lowExit+=Time.deltaTime;
                    if(lowExit<.48f && !air && !climb && !wall && !Track.Gripping)
                    {
                        underBeam = true;
                        float hold=mix*Mathf.SmoothStep(1,0,Mathf.InverseLerp(.13f,.48f,lowExit));
                        low=Mathf.Max(low,hold);
                        drop=Mathf.Max(drop,.53f*hold);
                        push=Mathf.Max(push,1.75f*hold);
                        tilt*=1-Mathf.Clamp01(hold);
                    }
                    if (underBeam || Track.Sliding || climb) flow = default;
                    else ComposeTravel(motion, heading, wall, air, mix, ref x, ref y, ref push);
                    wasGrip=Track.Gripping;
                    wasWall=wall;
                    wasAir=air;
                    push+=Mathf.Clamp(approach,-.65f,1.75f)*mix;
                    y+=bias*mix;
                    tilt*=mix;
                    depth=Mathf.Lerp(.48f,air ? .26f : .22f,mix);
                    vertical=Mathf.Lerp(originalVerticalDamping,Track.Gripping ? .47f : .38f,mix);
                }
            }
            else
            {
                flow = default;
                lead=bend=0;
                previousHeading=Vector3.zero;
                wasGrip=wasWall=wasAir=false;
                lowExit=departure=1;
            }
            // Keep the runner visible through the faster post-release descent.
            var pose = player.CurrentPose;
            grappleFlight = pose == MotionPose.Grappling || (grappleFlight && pose == MotionPose.Falling);
            if (grappleFlight && DynamicLens)
            {
                vertical = Mathf.Min(vertical, .28f);
                depth = Mathf.Min(depth, .32f);
            }
            if(shot)
            {
                pitch=Mathf.SmoothDamp(pitch,tilt,ref pitchRate,.18f,68);
                lowPass=Mathf.Lerp(lowPass,Mathf.Clamp01(low),1-Mathf.Exp(-14*Time.deltaTime));
                shot.Pitch=pitch;
                shot.LowPass=lowPass;
            }
            // Preserve the authored one-sample lag under beams. The clearance solver
            // uses eye position to pitch the same transform that supplies movement yaw.
            if (player.CameraRig is CinemachineFusionCameraRig cameraRig)
                cameraRig.ShotPush = underBeam ? previousPush : push;
            previousPush = push;
            if (framing)
            {
                framing.m_YDamping=Mathf.Lerp(framing.m_YDamping,vertical,blend);
                framing.m_ZDamping=Mathf.Lerp(Mathf.Min(originalDepthDamping,depth),.055f,Mathf.Clamp01(slideDrop*2));
                if (drop>0 || slideDrop>0)
                {
                    slideDrop=Mathf.Lerp(slideDrop,drop,1-Mathf.Exp(-18*Time.deltaTime));
                    if(drop==0 && slideDrop<.001f) slideDrop=0;
                    framing.m_TrackedObjectOffset=baseOffset-Vector3.up*slideDrop;
                }
                framing.m_ScreenX = Mathf.SmoothDamp(framing.m_ScreenX,x,ref horizontalVelocity,.24f);
                framing.m_ScreenY = Mathf.SmoothDamp(framing.m_ScreenY,y,ref verticalVelocity,.22f);
            }
            rig.m_Lens.Dutch = Mathf.SmoothDamp(rig.m_Lens.Dutch, baseRoll + bank, ref bankVelocity, 0.2f);
            rig.m_Lens.FieldOfView = Mathf.SmoothDamp(rig.m_Lens.FieldOfView, baseFov + widen, ref fovVelocity, curves ? curves.response : .23f);
        }

        private struct Travel
        {
            public WallTraversalSurface Surface;
            public float Crossing, Recovery;
            public bool PoleFlight;
        }

        private Travel flow;
        public Vector3? FramedBarPosition
        {
            get
            {
                var target = flow.Surface && flow.Crossing <= 0 ? flow.Surface.KickTarget : null;
                return target && target.isActiveAndEnabled ? target.transform.position : (Vector3?)null;
            }
        }

        private static float Ease(float start, float end, float value) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, value));

        // Only change the subject's screen position and dolly target. The existing screen
        // springs and rig distance filter integrate these targets once, after composition.
        private void ComposeTravel(in MotionSnapshot motion, Vector3 heading, bool wall, bool air,
            float mix, ref float x, ref float y, ref float push)
        {
            if (wall && !wasWall)
            {
                flow = default;
                // Read the authored landing bar once on contact. No per-frame target search.
                Vector3 inward = Vector3.Cross(Vector3.up, heading) * departureSide;
                if (Physics.Raycast(motion.Position + Vector3.up, inward, out var hit, 1.6f,
                    player.LayerData.GroundLayer, QueryTriggerInteraction.Ignore))
                    flow.Surface = hit.collider.GetComponent<WallTraversalSurface>();
            }
            if (air && !wasAir)
            {
                flow.Crossing = wasWall ? player.CrossingSeconds : 0; // Jumping clears this at the apex.
                flow.PoleFlight = wasGrip && fromPole;
                flow.Recovery = 0;
            }
            if (!air && !wall)
            {
                if (flow.PoleFlight && wasAir && !Track.Gripping) flow.Recovery = .48f;
                flow.PoleFlight = false;
                flow.Crossing = 0;
                flow.Surface = null;
            }

            if (!flow.Surface && !flow.PoleFlight && flow.Crossing <= 0 && flow.Recovery <= 0)
                return;

            Vector3 forward = rig.transform.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            // A manual look away fades the lead. Never follow the orbit tangent while aiming.
            float weight = Mathf.Clamp01(mix) * Ease(.18f, .62f, Vector3.Dot(forward, heading));
            float age = Mathf.Max(0, departure - Time.deltaTime);
            if (flow.Surface && (wall || (air && flow.Crossing <= 0)))
            {
                var bar = FramedBarPosition;
                float near = 0;
                if (bar.HasValue)
                {
                    Vector3 offset = bar.Value - motion.Position;
                    float ahead = Vector3.Dot(offset, forward);
                    near = Ease(25, 12, ahead) * Ease(3, 8, ahead);
                    float side = Mathf.Clamp(Vector3.Dot(offset, right) / Mathf.Max(1, ahead) * 2.5f, -1, 1);
                    x -= .067f * side * near * weight;
                    y += .062f * near * weight;
                }
                // Open the view along the outside shoulder before a long transfer.
                float wide = wall && flow.Surface.TransferSeconds > 0 ? 1 - near : 0;
                x += departureSide * .035f * wide * weight;
                push -= (.46f * near + .36f * wide) * weight;
            }
            else if (air && flow.Crossing > 0)
            {
                weight *= 1 - Ease(flow.Crossing, flow.Crossing + .22f, age);
                float t = Mathf.Clamp01(age / flow.Crossing);
                float handoff = Ease(.29f, .89f, t);
                float arc = 4 * t * (1 - t);
                // Leave space to jump into, then put the runner on the receiving wall's side
                // before contact. The flight persists across Jumping -> Falling.
                float side = Mathf.Clamp(Vector3.Dot(heading, right) * 1.6f, -1, 1);
                x = Mathf.Lerp(x, centerX + side * Mathf.Lerp(-.158f, .126f, handoff), weight);
                y += weight * (.04f - .068f * handoff);
                push -= .64f * arc * weight;
            }
            else if (air && flow.PoleFlight)
            {
                // Carry the grip shoulder through release, drift across the center line,
                // then show more of the deck during descent.
                float drift = Ease(.13f, .62f, age);
                float fall = Ease(0, 8, -motion.VerticalSpeed);
                float side = departureSide * Mathf.Lerp(.117f, -.052f, drift);
                x = Mathf.Lerp(x, centerX + side * (1 - fall), weight);
                y += (.047f * (1 - drift) - .063f * fall) * weight;
                push -= (.51f * Ease(0, .22f, age) * (1 - drift) + .35f * fall) * weight;
            }
            else if (flow.Recovery > 0 && !Track.Gripping)
            {
                // Absorb the first roll push, then return the authored lens its full weight.
                float settle = Ease(0, .48f, flow.Recovery) * weight;
                x = Mathf.Lerp(x, centerX, settle);
                y += .064f * settle;
                push -= .58f * settle;
                flow.Recovery = Mathf.Max(0, flow.Recovery - Time.deltaTime);
            }
            if (weight > 0)
                x = Mathf.Lerp(x, Mathf.Clamp(x, centerX - .184f, centerX + .184f), weight);
        }

        private void OnDisable()
        {
            if (player && player.CameraRig is CinemachineFusionCameraRig cameraRig) cameraRig.ShotPush=0;
            ClearShot();
            bankVelocity = fovVelocity = 0f;
            if (framing)
            {
                framing.m_YDamping=originalVerticalDamping;
                framing.m_ZDamping = originalDepthDamping;
                framing.m_TrackedObjectOffset=baseOffset;
                slideDrop=0;
                framing.m_ScreenX = centerX;
                framing.m_ScreenY = centerY;
                horizontalVelocity = verticalVelocity = 0;
            }
            if (!rig) return;
            rig.m_Lens.FieldOfView = baseFov;
            rig.m_Lens.Dutch = baseRoll;
        }
    }
}
