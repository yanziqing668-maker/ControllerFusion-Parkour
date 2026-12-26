using UnityEngine;

namespace ControllerFusion.Samples
{
    [CreateAssetMenu(menuName = "Controller Fusion/Movement and Animancer Profile")]
    public sealed class FlowProfile : ScriptableObject
    {
        internal const string Path = "Assets/ControllerFusion/Configs/FlowProfile.asset";

        [System.Serializable]
        internal sealed class Transition
        {
            public BlendPose action;
            public AnimationClip clip;
            public bool stripTurn;
            [Min(.01f)] public float fadeIn, fadeOut, interrupt = .085f;
            [Min(0)] public float releaseAt, offset;
            [Range(0, 1)] public float weight;
            [Range(.2f, 2)] public float rate = 1;
            public AnimationCurve ease = AnimationCurve.EaseInOut(0, 0, 1, 1);
        }

        public MomentumPolicy momentum = new MomentumPolicy
        {
            jumpLimit = 9.5f, jumpRetention = .88f, airAcceleration = 7.5f,
            vaultLimit = 9.2f, vaultRetention = .96f, mantleLimit = 7.2f,
            slideRetention = .79f, rollCompression = .43f
        };
        [Tooltip("Normalized start, full weight, release, end for the running mantle.")]
        public Vector4 handPress = new Vector4(0, .27f, .40f, .67f);
        public Vector4 leadFoot = new Vector4(.42f, .62f, .77f, .98f);
        internal static float Envelope(Vector4 window, float phase) =>
            new FlowCore.ContactWindow(window.x, window.y, window.z, window.w).Weight(phase);

        private static bool Ordered(Vector4 v) =>
            v.x >= 0 && v.x < v.y && v.y <= v.z && v.z < v.w && v.w <= 1;

        [SerializeField] internal Transition[] transitions;
        internal bool Valid()
        {
            int mask = 0;
            if (!Ordered(handPress) || !Ordered(leadFoot) || momentum == null || transitions == null) return false;
            foreach (var t in transitions)
            {
                if (t == null || !t.clip || !t.clip.humanMotion || t.offset < 0 || t.offset >= t.clip.length ||
                    t.ease == null || t.ease.length < 2 || t.fadeIn <= 0 || t.fadeOut <= 0 || t.interrupt <= 0 || t.action <= BlendPose.None ||
                    t.action > BlendPose.SprintLand || (mask & (1 << (int)t.action)) != 0) return false;
                mask |= 1 << (int)t.action;
            }
            return mask == (1 << ((int)BlendPose.SprintLand + 1)) - 2;
        }
    }
}
