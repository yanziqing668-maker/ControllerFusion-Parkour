using System;
using UnityEngine;

namespace ControllerFusion.Samples
{
    [Serializable]
    public sealed class WallRunStyle
    {
        [InspectorName("入墙步相"), Range(0, 1)] public float entryPhase;

        [Header("蹬步")]
        [InspectorName("髋部离墙净距（米）"), Range(.38f, .62f)] public float hipDistance = .52f;
        [InspectorName("腾空时髋部离墙位移（米）"), Range(0, .18f)] public float rebound = .042f;
        [InspectorName("承重时髋部前移（米）"), Range(0, .1f)] public float supportAdvance = .018f;
        [InspectorName("脚步承重 → 重心升降（米）")]
        [Tooltip("横轴从腾空到踩实。正值抬升，负值下沉。")]
        public AnimationCurve stepHeight = AnimationCurve.Linear(0f, .056f, 1f, -.028f);

        [Header("上身")]
        [InspectorName("肩线反摆（度）"), Range(0, 20)] public float shoulderTurn = 7f;
        [InspectorName("承重时转肩（度）"), Range(0, 20)] public float supportTurn = 5f;
        [InspectorName("侧倾（度）"), Tooltip("X 基础侧倾，Y 承重时额外侧倾。")]
        public Vector2 brace = new(5f, 4f);
        [InspectorName("自由臂前后摆幅（度）"), Range(0, 65)] public float freeArmSweep = 18f;

        [Header("蹬离")]
        [InspectorName("离墙时间（秒）→ 蹬离发力")]
        [Tooltip("先转肩，再带动骨盆与摆臂。曲线首尾请回到零。")]
        public AnimationCurve kick = new();
        [InspectorName("重心离墙位移（米）"), Range(0, .15f)] public float kickShift;
        [InspectorName("髋部与肩线转角（度）"), Tooltip("X 髋部蹬出，Y 肩线先转，Z 肩线回正。")]
        public Vector3 kickTurn;
        [InspectorName("自由蹬离摆腿（度）"), Tooltip("X 靠墙侧，Y 外侧。")] public Vector2 kickLegs;
        [InspectorName("自由蹬离摆臂（度）"), Tooltip("X 靠墙侧，Y 外侧。")] public Vector2 kickArms;
    }
}
