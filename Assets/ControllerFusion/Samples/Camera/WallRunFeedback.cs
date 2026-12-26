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
        private float lowExit=1;
        private bool fromPole;
        private bool wasGrip, wasWall, wasAir;
        private Vector3 lastRoot;
        private void ClearShot()
        {
            pitch=pitchRate=lowPass=departureSide=gripSide=0;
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
            if (framing) framing.m_ZDamping = Mathf.Min(originalDepthDamping, 0.48f);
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
                    bool air=state==MotionPose.Jumping || state==MotionPose.Falling;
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
                        float hold=mix*Mathf.SmoothStep(1,0,Mathf.InverseLerp(.13f,.48f,lowExit));
                        low=Mathf.Max(low,hold);
                        drop=Mathf.Max(drop,.53f*hold);
                        push=Mathf.Max(push,1.75f*hold);
                        tilt*=1-Mathf.Clamp01(hold);
                    }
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
                lead=bend=0;
                previousHeading=Vector3.zero;
                wasGrip=wasWall=wasAir=false;
                lowExit=departure=1;
            }
            if(shot)
            {
                pitch=Mathf.SmoothDamp(pitch,tilt,ref pitchRate,.18f,68);
                lowPass=Mathf.Lerp(lowPass,Mathf.Clamp01(low),1-Mathf.Exp(-14*Time.deltaTime));
                shot.Pitch=pitch;
                shot.LowPass=lowPass;
            }
            if (player.CameraRig is CinemachineFusionCameraRig cameraRig) cameraRig.ShotPush=push;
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
