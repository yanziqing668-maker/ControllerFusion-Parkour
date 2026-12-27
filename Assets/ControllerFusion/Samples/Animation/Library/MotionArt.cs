using UnityEngine;

namespace ControllerFusion.Samples
{
    // A single shared, read-only direction sheet for the visible pose. MotionSet
    // still owns the controller slots and FlowProfile still owns Motor settings.
    [CreateAssetMenu(menuName = "Controller Fusion/Motion Art")]
    public sealed class MotionArt : ScriptableObject
    {
        public const string Key = "MotionArt";

        [InspectorName("疾跑与回冲")] public SprintStyle sprint = new();
        [InspectorName("贴墙与蹬步")] public WallRunStyle wall = new();
        [InspectorName("双墙跨越与迎墙")] public TransferStyle transfer = new();
        [InspectorName("蹬墙翻转接杆")] public BarFlightStyle flight = new();
        [InspectorName("钩索摆荡")] public GrappleStyle grapple = new();
        [InspectorName("动作衔接")] public HandoffStyle handoff = new();
        [InspectorName("衣摆与发束的响应")] public FollowStyle follow = new();

        [Tooltip("仅替换默认墙跑。清空恢复动作总库的原片，动作槽手工替换始终优先。")]
        [InspectorName("墙跑循环片")] public AnimationClip wallLoop;

        public bool CanUseLoop(MotionSlot slot) =>
            wallLoop && wallLoop.humanMotion && wallLoop.isLooping && wallLoop.length > 0 &&
            (!slot || (slot.clip == slot.baseline && slot.eventDelay == 0));
    }

    [System.Serializable]
    public sealed class GrappleStyle
    {
        [Tooltip("按绳索方向采样腾空姿势。留空时使用悬挂底姿。")]
        [InspectorName("持索腾空片段")] public AnimationClip swing;
        [InspectorName("持索片段混合"), Range(0, 1)] public float swingWeight = .54f;
        [InspectorName("每次翻转（秒）"), Range(.60f, .95f)] public float turnSeconds = .64f;
        [InspectorName("落地准备（秒）"), Range(.12f, .35f)] public float landingLead = .18f;
        [InspectorName("出手时间（秒）"), Range(.04f, .25f)] public float reachTime = .105f;
        [InspectorName("松手过渡（秒）"), Range(.04f, .3f)] public float releaseTime = .16f;
        [InspectorName("上身后仰（度）"), Range(0, 35)] public float lean = 19;
        [InspectorName("伸臂比例"), Range(.65f, .995f)] public float extension = .969f;
        [InspectorName("收膝幅度"), Range(0, 1)] public float tuck = .76f;
        [InspectorName("索宽（米）"), Range(.015f, .09f)] public float width = .061f;
        [InspectorName("索线颜色")] public Color tint = new(.43f, .94f, 1f);
    }

    [System.Serializable]
    public sealed class HandoffStyle
    {
        [InspectorName("入墙原片淡入（秒）"), Range(.04f, .2f)] public float wallFade = .13f;
        [InspectorName("接墙姿势响应（秒）"), Range(.02f, .12f)] public float wallResponse = .054f;
        [InspectorName("换墙蹬出（秒）"), Range(.06f, .23f)] public float pushOff = .13f;
        [InspectorName("迎墙抬手至展开（秒）")] public Vector2 reach = new(.12f, .30f);
        [InspectorName("接墙伸腿距离（米）"), Range(.5f, 5f)] public float presentBoot = 3.1f;
        [InspectorName("接墙全力迎接距离（米）"), Range(0, 2f)] public float fullReach = 1.35f;
    }
}
