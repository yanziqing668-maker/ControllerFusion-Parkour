using UnityEngine;
using Animancer;

namespace ControllerFusion.Samples
{
    [CreateAssetMenu(menuName="Controller Fusion/Landing Action")]
    public sealed class LandingAction : ScriptableObject
    {
        public ClipTransition transition = new ClipTransition { Speed=1, NormalizedStartTime=0 };
        [Range(.01f,1)] public float weight=.24f;
        [Min(0)] public float releaseAt=.115f;
        [Min(.01f)] public float fadeOut=.24f, interrupt=.085f;
        public AnimationCurve ease=AnimationCurve.EaseInOut(0,0,1,1);
        public bool Valid => transition != null && transition.IsValid && transition.Clip.humanMotion &&
            (float.IsNaN(transition.Speed) || transition.Speed>0) && transition.FadeDuration>=0 && ease!=null && ease.length>=2 &&
            weight>0 && releaseAt>=0 && fadeOut>0 && interrupt>0;
        [System.NonSerialized] private FlowProfile.Transition cached;
        private void OnValidate() => cached=null;
        internal FlowProfile.Transition Settings() => cached ??= new FlowProfile.Transition {
            clip=transition.Clip, fadeIn=transition.FadeDuration, weight=weight, ease=ease,
            releaseAt=releaseAt, fadeOut=fadeOut, interrupt=interrupt, rate=float.IsNaN(transition.Speed) ? 1 : transition.Speed
        };
    }
}
