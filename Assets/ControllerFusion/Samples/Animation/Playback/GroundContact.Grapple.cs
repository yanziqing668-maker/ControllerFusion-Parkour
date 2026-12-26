using UnityEngine;

namespace ControllerFusion.Samples
{
    internal sealed partial class GroundContact
    {
        private float grappleWeight;
        private Vector3 grappleDirection;

        // Only the rendered skeleton follows the cable. The loaded hand leads,
        // the opposite leg folds through, then both legs sweep forward on the upswing.
        internal void Grapple(Vector3? anchor, bool releasing, Vector3 velocity)
        {
            if (!anchor.HasValue && (!releasing || grappleWeight <= 0))
            {
                grappleWeight = 0;
                return;
            }
            var style = art.grapple;
            float duration = anchor.HasValue ? style.reachTime : style.releaseTime;
            grappleWeight = Mathf.MoveTowards(grappleWeight, anchor.HasValue ? 1 : 0,
                Time.deltaTime / Mathf.Max(.01f, duration));
            float w = Mathf.SmoothStep(0, 1, grappleWeight);
            if (anchor.HasValue) grappleDirection = (anchor.Value - rightArm.position).normalized;
            float lift = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-5, 9, velocity.y));
            float sweep = Mathf.Clamp01(-Vector3.Dot(grappleDirection, root.forward));
            float reach = Mathf.Clamp01(Vector3.Dot(grappleDirection, root.forward));
            float lean = style.lean * w * (.45f + lift * .55f + sweep);
            hips.rotation = Quaternion.AngleAxis(-lean, root.right) * hips.rotation;
            spine.rotation = Quaternion.AngleAxis((-24 * reach + 14 * sweep) * w, root.up) * spine.rotation;
            if (head) head.rotation = Quaternion.AngleAxis(lean * .7f, root.right) * head.rotation;

            float arm = Vector3.Distance(rightArm.position, rightElbow.position) +
                Vector3.Distance(rightElbow.position, rightHand.position);
            var aim = (grappleDirection + root.right * .09f).normalized;
            var hand = Vector3.Slerp(rightHand.position - rightArm.position, aim * (arm * style.extension), w);
            SolveChain(rightArm, rightElbow, rightHand, rightArm.position + hand, false,
                root.right - root.forward, w);
            var balance = -root.right * (.46f - .23f * reach) - root.forward * (.16f + .27f * reach)
                - root.up * (.12f + .19f * reach);
            SolveChain(leftArm, leftElbow, leftHand, Vector3.Lerp(leftHand.position,
                leftArm.position + balance, w), false, -root.right - root.forward, w);
            float fold = style.tuck * (.45f + .55f * lift);
            left.PlaceInFlight(root.forward * (.20f + .5f * sweep) - root.up * (.88f - .65f * fold)
                - root.right * .12f, root.forward - root.right * .18f, w);
            right.PlaceInFlight(root.forward * (-.37f - .34f * reach + .7f * sweep) - root.up * (.82f - .26f * reach)
                + root.right * .10f, root.forward + root.right * .16f, w);
        }
    }
}
