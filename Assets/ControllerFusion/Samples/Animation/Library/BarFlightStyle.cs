using UnityEngine;

namespace ControllerFusion.Samples
{
    [System.Serializable]
    public sealed class BarFlightStyle
    {
        internal bool Configured => drive.length > 1 && tuck.length > 1 &&
            unfold.length > 1 && pushFoot.sqrMagnitude > 0 && reach.sqrMagnitude > 0;

        [InspectorName("翻转进度 → 播放速度倍率")]
        [Tooltip("只用于目标横杆和预计飞行时间都已确定的动作。保留动作片的原始帧率限制。")]
        public AnimationCurve tempo = new();
        [InspectorName("飞行进度 → 蹬离展体")]
        public AnimationCurve drive = new();
        [InspectorName("飞行进度 → 收膝翻转")]
        public AnimationCurve tuck = new();
        [InspectorName("飞行进度 → 伸手接杆")]
        public AnimationCurve unfold = new();
        [InspectorName("蹬离脚（腿长）"), Tooltip("角色躯干空间，X 朝墙，Y 朝头，Z 朝前。")]
        public Vector3 pushFoot;
        [InspectorName("领膝脚（腿长）")] public Vector3 leadFoot;
        [InspectorName("收身内脚（腿长）")] public Vector3 inside;
        [InspectorName("收身外脚（腿长）")] public Vector3 outside;
        [InspectorName("展开后脚（腿长）"), Tooltip("角色前向空间，X 朝离开的墙，Y 向上，Z 朝前。")]
        public Vector3 trail;
        [InspectorName("接杆伸手（米）")] public Vector3 reach;
        [InspectorName("领先手优势"), Range(0, .45f)] public float handLead = .26f;
        [InspectorName("收身摆臂（度）"), Range(0, 65)] public float armSweep = 49;
        [InspectorName("展开时手臂最大转速（度/秒）"), Range(600, 1600)] public float armRate = 1030;
    }
}
