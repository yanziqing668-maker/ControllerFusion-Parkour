using UnityEngine;

namespace ControllerFusion.Samples
{
    [System.Serializable]
    public sealed class FollowStyle
    {
        [InspectorName("步幅饱和距离（米）"), Range(.3f, 1.4f)] public float stride = .72f;
        [InspectorName("速度 → 步态跟随权重")]
        public AnimationCurve response = AnimationCurve.EaseInOut(1.8f, 0, 8.5f, 1);
        [InspectorName("腰侧摆动（度）"), Tooltip("X 横摆，Y 上扬，Z 两角交替抬高。")]
        public Vector3 beltWave = new(22, 11, 12);
        [InspectorName("金边摆动（度）"), Tooltip("X 横摆，Y 上扬，Z 两角交替抬高。")]
        public Vector3 edgeWave = new(37, 19, 21);
        [InspectorName("马尾摆动（度）"), Tooltip("X 有符号横摆，Y 步间起伏，Z 高速后扬。")]
        public Vector3 ponytail = new(-69, 23, 39);

        internal Vector2 Sample(float lead, float speed)
        {
            float reach = Mathf.Clamp(lead / Mathf.Max(.01f, stride), -1, 1);
            // Signed lead changes direction once per step. Spread peaks on both feet.
            return new Vector2(reach, 2 * reach * reach - .85f) * Mathf.Clamp01(response.Evaluate(speed));
        }
    }
}
