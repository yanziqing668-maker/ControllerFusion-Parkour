using UnityEngine;
namespace ControllerFusion.Samples
{
    // Source identity stays on the slot. Designers edit a playable clip or restore the shipped one.
    public sealed class MotionSlot : ScriptableObject
    {
        [HideInInspector] public string id;
        [HideInInspector] public AnimationClip original, baseline;
        public AnimationClip clip;
        [Min(0)] public float eventDelay;
        [Min(.01f)] public float fadeIn=.14f, fadeOut=.16f, interrupt=.11f;
        [Min(0)] public float releaseAt=.97f, offset;
        [Range(0,1)] public float weight=1;
        [Range(.2f,2)] public float rate=1;
        public AnimationCurve ease=AnimationCurve.EaseInOut(0,0,1,1);
        [Min(0)] public float endTime;
        public AnimationCurve airTiming;
        public bool Air => id is "Pose/FrontAir" or "Pose/SideAir" or "Pose/Layout" or "Pose/SideTwist";
        internal AirCore.AirClock Clock()
        {
            if(!Air || airTiming==null || airTiming.length<2)return null;
            var markers=new AirCore.AirMarker[airTiming.length];
            for(int i=0;i<markers.Length;i++)
            {
                var k=airTiming[i];
                markers[i]=new AirCore.AirMarker(k.time,k.value*30,k.outTangent*30);
            }
            return AirCore.AirCurve.TryCreate(markers,out var curve)?new AirCore.AirClock(curve):null;
        }
        public bool Pose => id!=null && id.StartsWith("Pose/",System.StringComparison.Ordinal);
        public bool Valid => clip && clip.humanMotion && clip.length>.01f && eventDelay>=0 && eventDelay<clip.length &&
            (!Pose || (fadeIn>0 && fadeOut>0 && interrupt>0 && weight>=0 && weight<=1 &&
            rate>=.2f && rate<=2 && offset>=0 && offset<clip.length && releaseAt>=0 &&
            float.IsFinite(fadeIn+fadeOut+interrupt+releaseAt) && ease!=null && ease.length>=2));
        internal FlowProfile.Transition Build(BlendPose pose) => new FlowProfile.Transition {
            action=pose, clip=clip, fadeIn=fadeIn, fadeOut=fadeOut, interrupt=interrupt,
            releaseAt=pose==BlendPose.HangSwing ? float.PositiveInfinity : releaseAt,
            weight=weight,offset=offset,rate=rate,ease=ease
        };
    }
}
