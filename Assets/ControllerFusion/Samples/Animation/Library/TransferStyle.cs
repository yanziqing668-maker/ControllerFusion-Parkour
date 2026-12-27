using System;
using UnityEngine;

namespace ControllerFusion.Samples
{
    [Serializable]
    public sealed class TransferStyle
    {
        [Serializable]
        public struct Pose
        {
            [InspectorName("重心位置（米）"), Tooltip("相对角色根节点。X 朝新墙，Y 向上，Z 沿跑道前进。")]
            public Vector3 center;
            [InspectorName("骨盆转角"), Tooltip("X 前倾，Y 转向新墙，Z 抬高靠墙侧。单位为度。")]
            public Vector3 pelvis;
            [InspectorName("肩线转角"), Tooltip("和骨盆一样，以前进方向为基准。肩可以先于骨盆转动。")]
            public Vector3 shoulders;
            [InspectorName("迎墙手"), Tooltip("从肩出发，单位为臂长。X 朝新墙，Y 向上，Z 向前。")]
            public Vector3 leadHand;
            [InspectorName("平衡手（臂长）")] public Vector3 freeHand;
            [InspectorName("领膝脚"), Tooltip("从大腿根出发，单位为腿长。X 朝新墙，Y 向上，Z 向前。")]
            public Vector3 leadFoot;
            [InspectorName("蹬墙脚（腿长）")] public Vector3 pushFoot;
        }

        [InspectorName("完整翻转所需飞行时间（秒）"), Range(.8f, 1.4f)] public float flipTime = 1;
        [InspectorName("翻转后开始迎墙（进度）"), Range(.65f, .95f)] public float openAt = .76f;

        [InspectorName("换墙节奏"), Tooltip("横轴为飞行进度，纵轴 0 到 4 分别对应下列五个姿势。")]
        public AnimationCurve timing = new();
        [InspectorName("离杆展体（秒）"), Tooltip("摆出到墙时，前半段展开，后半段由迎墙距离接管。")]
        public AnimationCurve release = new();

        [InspectorName("0　压步离墙")]
        public Pose push;
        [InspectorName("1　转肩提膝")]
        public Pose drive;
        [InspectorName("2　空中跨步")]
        public Pose flight;
        [InspectorName("3　迎手收腿")]
        public Pose gather;
        [InspectorName("4　下踩接墙")]
        public Pose step;

        // Only a positive duration identifies a wall-to-wall transfer.
        // Other fast kicks (including bar launches) retain the normal selection.
        internal bool AllowsTurn(float crossing) => crossing <= 0 || crossing >= flipTime;
        internal float Arrival(float progress) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(openAt, 1, progress));

        // A new or incomplete sheet must not aim the hips at the Motor origin.
        internal bool Configured => push.center.y > 0 && drive.center.y > 0 &&
            flight.center.y > 0 && gather.center.y > 0 && step.center.y > 0;

        // Catmull-Rom keeps velocity continuous at the poses, including when the
        // wrist changes direction before the trailing heel catches up.
        internal Pose Sample(float key)
        {
            key = Mathf.Clamp(key, 0, 4);
            int i = Mathf.Min(3, Mathf.FloorToInt(key));
            Pose a = At(i - 1), b = At(i), c = At(i + 1), d = At(i + 2);
            float t = key - i, s = 1 - t;
            Vector3 Curve(Vector3 p, Vector3 q, Vector3 r, Vector3 u) =>
                q + (r - q) * (t * t * (3 - 2 * t)) + .5f * t * s * ((r - p) * s - (u - q) * t);

            return new Pose {
                center = Curve(a.center, b.center, c.center, d.center),
                pelvis = Curve(a.pelvis, b.pelvis, c.pelvis, d.pelvis),
                shoulders = Curve(a.shoulders, b.shoulders, c.shoulders, d.shoulders),
                leadHand = Curve(a.leadHand, b.leadHand, c.leadHand, d.leadHand),
                freeHand = Curve(a.freeHand, b.freeHand, c.freeHand, d.freeHand),
                leadFoot = Curve(a.leadFoot, b.leadFoot, c.leadFoot, d.leadFoot),
                pushFoot = Curve(a.pushFoot, b.pushFoot, c.pushFoot, d.pushFoot)
            };
        }

        private Pose At(int i) => i <= 0 ? push : i == 1 ? drive : i == 2 ? flight : i == 3 ? gather : step;
    }
}
