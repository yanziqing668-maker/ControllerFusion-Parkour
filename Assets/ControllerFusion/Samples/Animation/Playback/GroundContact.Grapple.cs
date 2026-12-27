using UnityEngine;

namespace ControllerFusion.Samples
{
    internal sealed partial class GroundContact
    {
        private float grappleWeight;
        private Vector3 grappleDirection;

        // As one line drops, lead the next cast with the right shoulder.
        // The free arm trails behind instead of spreading both arms sideways.
        internal void PrepareCast(Vector3 target, float amount)
        {
            float w = Mathf.SmoothStep(0, 1, amount);
            var aim = (target - rightArm.position).normalized;
            hips.rotation = Quaternion.AngleAxis(-12 * w, root.right) * hips.rotation;
            spine.rotation = Quaternion.AngleAxis(-22 * w, root.up) * spine.rotation;
            ReachPole(rightArm.position + aim * .46f + root.up * .2f, true, w);
            ReachPole(leftArm.position - root.right * .37f - root.forward * .28f - root.up * .24f, false, w);
            right.PlaceInFlight(root.forward * .25f - root.up * .52f + root.right * .14f,
                root.forward + root.right * .2f, w);
            left.PlaceInFlight(-root.forward * .52f - root.up * .78f - root.right * .16f,
                root.forward - root.right * .12f, w);
        }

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
            // Preserve the free arm and leg swing of the authored take. The
            // right hand always gets the full cable alignment.
            float balanceWeight = style.swing ? (1 - style.swingWeight) * w : w;
            var balance = -root.right * (.46f - .23f * reach) - root.forward * (.16f + .27f * reach)
                - root.up * (.12f + .19f * reach);
            SolveChain(leftArm, leftElbow, leftHand, Vector3.Lerp(leftHand.position,
                leftArm.position + balance, balanceWeight), false, -root.right - root.forward, balanceWeight);
            float fold = style.tuck * (.45f + .55f * lift);
            left.PlaceInFlight(root.forward * (.20f + .5f * sweep) - root.up * (.88f - .65f * fold)
                - root.right * .12f, root.forward - root.right * .18f, balanceWeight);
            right.PlaceInFlight(root.forward * (-.37f - .34f * reach + .7f * sweep) - root.up * (.82f - .26f * reach)
                + root.right * .10f, root.forward + root.right * .16f, balanceWeight);
        }
    }
}
