using UnityEngine;
namespace ControllerFusion.Samples
{
    public sealed class MotionSet : ScriptableObject
    {
        public enum AirMove { 前翻, 侧翻, 展体, 侧旋 }
        public AirMove barStraight=AirMove.展体, barSide=AirMove.侧旋;
        public AirMove poleNegative=AirMove.展体, polePositive=AirMove.侧旋;
        public AirMove kickLeft=AirMove.侧旋, kickRight=AirMove.前翻;
        [Range(.2f,.95f)] public float sideThreshold=.6f;
        [Range(8,18)] public float kickSpeed=11.5f;
        [InspectorName("蹬墙接杆提前展开（秒）"),Range(.05f,.2f)] public float barReachLead=.125f;
        [InspectorName("双墙跨步强度"),Range(0,1)] public float transferStride=1;
        [InspectorName("摆出迎墙提前量（米）"),Range(2,9)] public float wallReachDistance=6.5f;
        [Header("衣摆跟随")]
        [InspectorName("衣摆混合权重"), Range(0,1)] public float hemWeight = 1f;
        [InspectorName("高速后摆角度"), Range(0,48)] public float hemLift = 35f;
        [InspectorName("下摆响应速度"), Range(.65f,1.5f)] public float hemResponse = 1f;
        [InspectorName("衣摆随步幅摆动"), Range(0,1.4f)] public float hemSwing = 1f;
        [Header("马尾跟随")]
        [InspectorName("马尾混合权重"), Range(0,1)] public float ponytailWeight = 1f;
        [InspectorName("马尾随步幅摆动"), Range(0,1.4f)] public float ponytailSwing = 1f;
        public AirMove Bar(float bias)=>Mathf.Abs(bias)>sideThreshold ? barSide : barStraight;
        public AirMove Pole(float sign)=>sign>0 ? polePositive : poleNegative;
        public AirMove Kick(int action)=>action<0 ? kickLeft : kickRight;
        internal static BlendPose PoseFor(AirMove move)=>move switch {
            AirMove.侧翻=>BlendPose.SideAir, AirMove.展体=>BlendPose.Layout,
            AirMove.侧旋=>BlendPose.SideTwist, _=>BlendPose.FrontAir };
        public MotionSlot AirSlot(AirMove move)=>Find("Pose/"+PoseFor(move));
        [Header("动作资源")]
        public FlowProfile flow;
        public LandingPalette landing;
        public JumpPalette jump;
        public SlideLens slide;
        public MotionSlot[] slots;
        [Range(420,1200)] public float catchDegrees=810;
        [Range(.06f,.24f)] public float wallBlend=.145f;
        [Range(.12f,.36f)] public float gatherTime=.245f;
        [Range(0,1)] public float gatherWeight=.85f;
        [InspectorName("横杆接入秒"),Range(.06f,.25f)] public float barIn=.12f;
        [InspectorName("竖杆接入秒"),Range(.06f,.25f)] public float poleIn=.16f;
        [InspectorName("横杆离手秒"),Range(.06f,.28f)] public float barOut=.185f;
        [InspectorName("竖杆离手秒"),Range(.06f,.28f)] public float poleOut=.16f;
        [InspectorName("接地收势秒"),Range(.06f,.25f)] public float recover=.125f;
        [InspectorName("抓杆交接权重")] public AnimationCurve catchEase=AnimationCurve.EaseInOut(0,0,1,1);
        [InspectorName("离杆交接权重")] public AnimationCurve releaseEase=new AnimationCurve(
            new Keyframe(0,0),new Keyframe(.46f,.56f,1.3f,1.3f),new Keyframe(1,1));
        [InspectorName("动作运镜强度"),Range(0,1.25f)] public float shotMix=1;
        [InspectorName("贴墙推近（米）"),Range(0,1.6f)] public float wallPush=1.05f;
        [InspectorName("握杆推近（米）"),Range(0,1.6f)] public float barPush=1.12f;
        [InspectorName("翻台推近（米）"),Range(0,1.65f)] public float climbPush=1.28f;
        [InspectorName("下落俯视（度）"),Range(0,18)] public float descentPitch=12;
        [InspectorName("离杆与蹬墙进度 → 推拉（米）")]
        public AnimationCurve travelPush=new AnimationCurve(new Keyframe(0,.70f),new Keyframe(.31f,-.54f),new Keyframe(1,0));
        [InspectorName("速度 → 视野增量")] public AnimationCurve speedView=new AnimationCurve(
            new Keyframe(0,0),new Keyframe(3,0),new Keyframe(8,4),new Keyframe(10,6),new Keyframe(15,11));
        [InspectorName("离杆进度 → 视野增量")] public AnimationCurve launchView=new AnimationCurve(
            new Keyframe(0,2),new Keyframe(.18f,5),new Keyframe(.56f,2),new Keyframe(1,0));
        [InspectorName("落地进度 → 视野回收")] public AnimationCurve impactView=new AnimationCurve(
            new Keyframe(0,1),new Keyframe(.24f,2.5f),new Keyframe(1,0));
        [InspectorName("弯道强度 → 侧倾")] public AnimationCurve curveBank=AnimationCurve.EaseInOut(0,0,1,1.55f);
        [InspectorName("横杆视野增量"),Range(0,10)] public float gripView=3.2f;
        [InspectorName("贴墙侧倾"),Range(0,6)] public float wallBank=2.9f;
        [InspectorName("视野响应秒"),Range(.06f,.4f)] public float response=.165f;
        [InspectorName("自然离墙翻滚收势秒"),Range(.4f,1)] public float wallRelease=.68f;
        [InspectorName("离墙淡出秒"),Range(.06f,.4f)] public float wallFade=.20f;
        internal static MotionSet Load()=>Resources.Load<MotionSet>("MotionSet");
        public MotionSlot Find(string id)
        {
            if(slots!=null) foreach(var s in slots) if(s && s.id==id)return s;
            return null;
        }
        internal static T Resolve<T>(T value,string fallback) where T: Object =>
            value ? value : Resources.Load<T>(fallback);
    }
}
