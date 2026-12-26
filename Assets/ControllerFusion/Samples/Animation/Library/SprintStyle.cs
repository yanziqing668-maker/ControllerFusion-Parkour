using System;
using UnityEngine;

namespace ControllerFusion.Samples
{
    [Serializable]
    public sealed class SprintStyle
    {
        [Tooltip("0 保留原片跑姿。调高后叠加前倾、转肩和摆臂，不影响落地回冲。")]
        [InspectorName("上身重塑权重"), Range(0, 1)] public float weight;
        [InspectorName("速度（米/秒）→ 发力")]
        public AnimationCurve drive = new();
        [InspectorName("启动发力时间（秒）"), Range(.02f, .3f)] public float takeUp = .105f;
        [InspectorName("全速前倾（度）"), Range(22, 45)] public float pitch = 34;
        [InspectorName("胸廓单侧转角（度）"), Range(10, 35)] public float twist = 23;
        [InspectorName("摆臂全幅时双脚前后间距（米）"), Range(.4f, 1.2f)] public float fullStride = .76f;
        [InspectorName("大臂后摆（度）"), Range(55, 100)] public float backswing = 82;
        [InspectorName("大臂前送（度）"), Range(0, 30)] public float forwardSwing = 16;
        [InspectorName("后摆、过髋、前送 → 肘部外展（度）")]
        public AnimationCurve elbowArc = new();
        [InspectorName("后摆与前送的屈肘角（度）")] public Vector2 elbowBend = new(48, 94);
        [InspectorName("小臂跟随延迟（秒）"), Range(.01f, .05f)] public float forearmLag = .026f;
        [InspectorName("着地后时间（秒）→ 回冲前倾（度）")]
        public AnimationCurve rebound = new();
    }
}
