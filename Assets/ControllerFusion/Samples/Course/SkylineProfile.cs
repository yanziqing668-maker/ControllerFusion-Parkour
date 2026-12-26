using UnityEngine;

namespace ControllerFusion.Samples
{
    [CreateAssetMenu(menuName = "Controller Fusion/Skyline Profile")]
    public sealed class SkylineProfile : ScriptableObject
    {
        [Header("前段 · 局部 Z（米），重新进入 Play 生效")]
        [InspectorName("滑铲横梁"), Range(80, 90)] public float beam = 87;
        [InspectorName("高台前沿"), Range(102, 106)] public float step = 104;
        [InspectorName("屋顶栏杆"), Range(116, 120)] public float rail = 118;
        [InspectorName("平台末端"), Range(129, 131)] public float edge = 130;
        [InspectorName("断口宽度"), Range(3, 4)] public float gap = 3.5f;

        [Header("续段 · 距各段起点（米）")]
        [InspectorName("首段栏杆"), Range(22, 25)] public float vault = 23.5f;
        [InspectorName("上层横梁"), Range(17, 21)] public float upperBeam = 19;
        [InspectorName("上层栏杆"), Range(47, 51)] public float upperRail = 49;
        [InspectorName("交替墙标记间距"), Range(19, 21)] public float zoneLength = 20;

        [Header("镜头 · 每次重开赛道生效")]
        [InspectorName("自动转向上限（度/秒）"), Range(60, 210)] public float turnRate = 135;
        [InspectorName("双墙出口切换进度"), Range(.6f, .95f)] public float ribbonExit = .74f;
        [InspectorName("续段出口切换进度"), Range(.6f, .95f)] public float spireExit = .70f;
        [InspectorName("交替墙出口切换进度"), Range(.8f, .99f)] public float weaveExit = .91f;

        internal SteeringSettings CaptureSteering() =>
            new SteeringSettings(turnRate, ribbonExit, spireExit, weaveExit);

        internal SkylineLayout Capture() => new SkylineLayout(beam, step, rail, edge, gap,
            vault, upperBeam, upperRail, zoneLength);
    }
}
