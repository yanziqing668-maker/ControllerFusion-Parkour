using UnityEngine;

namespace ControllerFusion
{
    [DefaultExecutionOrder(10)]
    [RequireComponent(typeof(ControllerFusionPlayer), typeof(Animator))]
    public sealed class FusionTraversalPresentation : MonoBehaviour
    {
        [SerializeField] private FusionTraversalAnimationProfile animationProfile;
        public FusionTraversalAnimationProfile AnimationProfile => animationProfile;
        private int animatorLayer => animationProfile.Layer;
        private int lowRequestHash;
        private int highRequestHash;
        private int vaultRequestHash;
        private int vaultStateHash;
        private ControllerFusionPlayer player;
        private Animator animator;
        private int lowStateHash;
        private int highStateHash;
        private int requestedStateHash;
        private float savedRate;
        private bool accelerated;

        private void RestoreRate()
        {
            if (accelerated && animator) animator.speed = savedRate;
            accelerated = false;
        }
        private bool firstContactMatched;
        private bool secondContactMatched;
        private FusionHangPresentation hangPresentation;

        private void Awake()
        {
            player = GetComponent<ControllerFusionPlayer>();
            animator = GetComponent<Animator>();
            if (animationProfile == null)
            {
                Debug.LogError("Assign a Traversal Animation Profile before playing this character.", this);
                enabled = false;
                return;
            }
            lowStateHash = Animator.StringToHash(animationProfile.LowClimb);
            highStateHash = Animator.StringToHash(animationProfile.HighClimb);
            vaultStateHash = Animator.StringToHash(animationProfile.Vault);
            lowRequestHash = Animator.StringToHash(animationProfile.LowClimbRequest);
            highRequestHash = Animator.StringToHash(animationProfile.HighClimbRequest);
            vaultRequestHash = Animator.StringToHash(animationProfile.VaultRequest);
            hangPresentation = new FusionHangPresentation(animator, animationProfile);
        }

        private void Update()
        {
            if (hangPresentation.Update(player.ActiveHang, player.SupportsFootIK))
                return;
            bool active = player.TryGetLowClimb(out LowClimbTarget target);
            int stateHash = active ? (target.IsVault ? vaultStateHash : target.IsHigh ? highStateHash : lowStateHash) : 0;
            if (requestedStateHash != stateHash)
            {
                RestoreRate();
                var flow = player.Flow;
                if (flow.Action == CarryAction.Vault && flow.Intensity > 0)
                {
                    savedRate = animator.speed;
                    animator.speed = savedRate * Mathf.Lerp(1, 2.15f, flow.Intensity);
                    accelerated = true;
                }
                requestedStateHash = stateHash;
                animator.SetBool(lowRequestHash, active && !target.IsHigh && !target.IsVault);
                animator.SetBool(highRequestHash, active && target.IsHigh);
                animator.SetBool(vaultRequestHash, active && target.IsVault);
                firstContactMatched = false;
                secondContactMatched = false;
                if (animator.isMatchingTarget)
                    animator.InterruptMatchTarget(false);
            }

            if (!active || animator.isMatchingTarget)
                return;

            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(animatorLayer);
            if (state.fullPathHash == requestedStateHash)
                MatchContacts(target, state.normalizedTime);
        }

        private void OnAnimatorMove()
        {
            var hang = player.ActiveHang;
            if (hang != null)
            {
                hangPresentation.Sample(hang);
                return;
            }
            if (requestedStateHash == 0)
                return;

            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(animatorLayer);
            if (state.fullPathHash != requestedStateHash && animator.IsInTransition(animatorLayer))
                state = animator.GetNextAnimatorStateInfo(animatorLayer);
            if (state.fullPathHash == requestedStateHash)
                player.QueueLowClimbRootMotion(animator.deltaPosition, animator.deltaRotation, state.normalizedTime);
        }

        private void MatchContacts(LowClimbTarget target, float time)
        {
            LowClimbProfile profile = player.LowClimb;
            if (target.IsVault)
            {
                MatchContact(ref firstContactMatched, target.HandAnchor, AvatarTarget.RightHand,
                    Vector3.one, time, new Vector2(0.10f, 0.24f));
                MatchContact(ref secondContactMatched, target.Standing, AvatarTarget.Root,
                    Vector3.one, time, new Vector2(0.50f, 0.92f));
            }
            else if (target.IsHigh)
            {
                MatchContact(ref firstContactMatched, target.FootAnchor, AvatarTarget.RightFoot,
                    Vector3.one, time, profile.HighFootWindow);
                MatchContact(ref secondContactMatched, target.HandAnchor, AvatarTarget.RightHand,
                    Vector3.one, time, profile.HighHandWindow);
            }
            else
            {
                MatchContact(ref firstContactMatched, target.HandAnchor, AvatarTarget.LeftHand,
                    Vector3.one, time, new Vector2(0f, profile.FullHandPositionEnd));
                MatchContact(ref secondContactMatched, target.HandAnchor + Vector3.up * 0.18f, AvatarTarget.LeftHand,
                    Vector3.up, time, new Vector2(profile.FullHandPositionEnd, profile.HandHeightEnd));
            }
        }

        private void MatchContact(ref bool matched, Vector3 anchor, AvatarTarget bone, Vector3 mask,
            float time, Vector2 window)
        {
            if (matched || time < window.x || time >= window.y || animator.isMatchingTarget)
                return;

            animator.MatchTarget(anchor, Quaternion.identity, bone, new MatchTargetWeightMask(mask, 0f),
                time, window.y, false);
            matched = true;
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (layerIndex != animatorLayer)
                return;

            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
            var hang = player.ActiveHang;
            if (hang != null)
            {
                hangPresentation.ApplyIK(hang);
                return;
            }

            if (!player.TryGetLowClimb(out LowClimbTarget target))
                return;
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(animatorLayer);
            if (state.fullPathHash != requestedStateHash)
                return;
            float time = state.normalizedTime;
            float contact = target.IsVault
                ? Mathf.InverseLerp(0.08f, 0.17f, time) * (1f - Mathf.InverseLerp(0.25f, 0.37f, time))
                : target.IsHigh
                ? Mathf.InverseLerp(0.17f, 0.29f, time) * (1f - Mathf.InverseLerp(0.36f, 0.55f, time))
                : Mathf.InverseLerp(0.02f, 0.10f, time) * (1f - Mathf.InverseLerp(0.25f, 0.44f, time));
            Vector3 anchor = target.HandAnchor;
            anchor.y = target.Edge.y + 0.02f;
            SetHand(target.IsHigh || target.IsVault ? AvatarIKGoal.RightHand : AvatarIKGoal.LeftHand, anchor, contact);
        }

        private void SetHand(AvatarIKGoal hand, Vector3 point, float weight)
        {
            animator.SetIKPositionWeight(hand, weight);
            animator.SetIKPosition(hand, point);
        }

        private void OnDisable()
        {
            RestoreRate();
            requestedStateHash = 0;
            hangPresentation?.Reset();
            if (animator == null || animationProfile == null)
                return;

            if (animator.isMatchingTarget)
                animator.InterruptMatchTarget(false);
            animator.SetBool(lowRequestHash, false);
            animator.SetBool(highRequestHash, false);
            animator.SetBool(vaultRequestHash, false);
        }
    }
}
