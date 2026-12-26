using UnityEngine;

namespace ControllerFusion.Samples
{
    [CreateAssetMenu(menuName = "Controller Fusion/Circuit Profile")]
    public sealed class CircuitProfile : ScriptableObject
    {
        [Header("下一次开跑生效，规则变化后重置本次游戏的赛道纪录")]
        [InspectorName("起跑计时距离（米）"), Range(.05f, 2f)] public float startDistance = .2f;
        [InspectorName("前段低于赛道原点判负（米）"), Range(1f, 15f)] public float drop = 4f;
        [InspectorName("续段低于当前参考面判负（米）"), Range(1f, 15f)] public float spireDrop = 6f;
        [InspectorName("冲线高度容差（米）"), Range(.05f, .5f)] public float finishHeight = .2f;
        [InspectorName("冲线垂直速度上限（米/秒）"), Range(.1f, 3f)] public float finishSpeed = 1f;

        internal CircuitRules Capture() =>
            new CircuitRules(startDistance, drop, spireDrop, finishHeight, finishSpeed);
    }
}
