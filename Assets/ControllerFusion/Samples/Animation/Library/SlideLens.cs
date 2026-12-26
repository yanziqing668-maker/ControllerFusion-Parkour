using UnityEngine;

namespace ControllerFusion.Samples
{
    public sealed class SlideLens : ScriptableObject
    {
        [InspectorName("镜头推近（米）")] public AnimationCurve push=new AnimationCurve(
            new Keyframe(0,0),new Keyframe(.22f,2.35f),new Keyframe(.64f,2.2f),new Keyframe(1,0));
        [Min(.1f), InspectorName("曲线时长（秒）")] public float duration=.83f;
        [InspectorName("视野增量（度）")] public AnimationCurve fov=new AnimationCurve(
            new Keyframe(0,0),new Keyframe(.22f,5),new Keyframe(.72f,3),new Keyframe(1,0));
        [InspectorName("跟随点下移（米）")] public AnimationCurve drop=new AnimationCurve(
            new Keyframe(0,0),new Keyframe(.23f,.60f),new Keyframe(.74f,.53f),new Keyframe(1,0));
        [InspectorName("肩侧偏移（屏宽）")] public AnimationCurve shoulder=new AnimationCurve(
            new Keyframe(0,0),new Keyframe(.3f,.085f),new Keyframe(.7f,.07f),new Keyframe(1,0));
        [InspectorName("速度线强度")] public AnimationCurve rush=new AnimationCurve(
            new Keyframe(0,0),new Keyframe(.15f,.74f),new Keyframe(.63f,.52f),new Keyframe(1,0));
    }
}
