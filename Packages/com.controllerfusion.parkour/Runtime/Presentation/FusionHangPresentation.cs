using System.Collections.Generic;
using UnityEngine;

namespace ControllerFusion
{
    /// <summary>Hanging phase playback, sampling and hand contact. Does not own movement.</summary>
    internal sealed class FusionHangPresentation
    {
        private readonly Animator animator;
        private readonly FusionTraversalAnimationProfile bindings;
        private readonly Dictionary<string, int> phaseHashes = new Dictionary<string, int>(FusionTraversalAnimationProfile.HangPhases.Count);
        private string phase;
        private int phaseHash;
        private int version = -1;
        private float? savedSpeed;

        private void RestoreSpeed()
        {
            if (savedSpeed.HasValue && animator) animator.speed = savedSpeed.Value;
            savedSpeed = null;
        }

        internal FusionHangPresentation(Animator animator, FusionTraversalAnimationProfile bindings)
        {
            this.animator = animator;
            this.bindings = bindings;
            foreach (string name in FusionTraversalAnimationProfile.HangPhases)
                phaseHashes.Add(name, Animator.StringToHash(bindings.HangState(name)));
        }

        internal bool Update(PlayerHangingState hang, bool supported)
        {
            if (hang == null)
            {
                RestoreSpeed();
                if (phase != null)
                    animator.CrossFadeInFixedTime(supported ? bindings.GroundedExit : bindings.AirborneExit,
                        0.08f, bindings.Layer);
                phase = null;
                return false;
            }

            if (hang.Phase == "Rise") return true;
            if (phase == null || version != hang.PhaseVersion)
            {
                RestoreSpeed();
                phase = hang.Phase;
                if (hang.FastCatch && (phase == "Catch" || phase == "PullUp"))
                {
                    savedSpeed = animator.speed;
                    animator.speed *= phase == "Catch" ? 2.65f : 1.65f;
                }
                version = hang.PhaseVersion;
                phaseHash = phaseHashes[phase];
                animator.CrossFadeInFixedTime(phaseHash, phase == "Idle" ? 0.16f : 0.08f,
                    bindings.Layer, 0f);
            }
            hang.IdleReady = phase == "Idle" && !animator.IsInTransition(bindings.Layer) &&
                animator.GetCurrentAnimatorStateInfo(bindings.Layer).fullPathHash == phaseHash;
            return true;
        }

        internal void Sample(PlayerHangingState hang)
        {
            var state = animator.GetCurrentAnimatorStateInfo(bindings.Layer);
            if (version == hang.PhaseVersion && !animator.IsInTransition(bindings.Layer) &&
                phase == hang.Phase && state.fullPathHash == phaseHash)
                hang.Sample(animator.deltaPosition, state.normalizedTime);
        }

        internal void ApplyIK(PlayerHangingState hang)
        {
            float t = hang.Progress;
            float weight = 0f;
            switch (hang.Phase)
            {
                case "Catch": weight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, 0.35f, t)); break;
                case "Idle":
                case "Left":
                case "Right": weight = 1f; break;
                case "PullUp": weight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.78f, t)); break;
            }
            SetHand(AvatarIKGoal.LeftHand, hang.HandTarget(-0.20f), weight);
            SetHand(AvatarIKGoal.RightHand, hang.HandTarget(0.20f), weight);
        }

        private void SetHand(AvatarIKGoal hand, Vector3 point, float weight)
        {
            animator.SetIKPositionWeight(hand, weight);
            animator.SetIKPosition(hand, point);
        }

        internal void Reset() { RestoreSpeed(); phase = null; version = -1; }
    }
}
