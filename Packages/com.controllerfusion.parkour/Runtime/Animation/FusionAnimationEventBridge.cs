using UnityEngine;

namespace ControllerFusion
{
    /// <summary>Receives the existing clips' events on the Animator GameObject.</summary>
    public sealed class FusionAnimationEventBridge : MonoBehaviour
    {
        private ControllerFusionPlayer player;

        private void Awake()
        {
            player = GetComponentInParent<ControllerFusionPlayer>();
        }

        public void TriggerOnMovementStateAnimationEnterEvent()
        {
            if (player != null && player.isActiveAndEnabled && player.Animation != null && !player.Animation.IsInTransition())
            {
                player.OnMovementStateAnimationEnterEvent();
            }
        }

        public void TriggerOnMovementStateAnimationExitEvent()
        {
            if (player != null && player.isActiveAndEnabled && player.Animation != null && !player.Animation.IsInTransition())
            {
                player.OnMovementStateAnimationExitEvent();
            }
        }

        public void TriggerOnMovementStateAnimationTransitionEvent()
        {
            if (player != null && player.isActiveAndEnabled && player.Animation != null && !player.Animation.IsInTransition())
            {
                player.OnMovementStateAnimationTransitionEvent();
            }
        }
    }
}
