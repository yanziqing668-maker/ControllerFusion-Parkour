using UnityEngine;

namespace ControllerFusion.Samples
{
    internal sealed partial class GroundContact
    {
        // In the inverted part of the trick, use the moving torso as the frame instead
        // of pulling knees towards world up. Unfold before the actual bar IK takes over.
        internal void TurnToBar(int side, float phase)
        {
            if (!art.flight.Configured) return;
            var middle = (leftArm.position + rightArm.position) * .5f;
            var up = (middle - hips.position).normalized;
            var front = Vector3.Cross(rightArm.position - leftArm.position, up).normalized;
            if (front.sqrMagnitude < .5f) return;
            var across = Vector3.Cross(up, front) * side;
            var style = art.flight;
            var freeLeg = side > 0 ? left : right;
            var wallLeg = side > 0 ? right : left;
            // Derive targets from a moving anatomical frame. The heel that
            // pushed off stays behind while the other knee leads the rotation.
            Vector3 Body(Vector3 v) => across * v.x + up * v.y + front * v.z;
            float drive = Mathf.Clamp01(style.drive.Evaluate(phase));
            float tuck = Mathf.Clamp01(style.tuck.Evaluate(phase));
            float bend = Mathf.Clamp01(drive + tuck);
            if (bend > 0)
            {
                float mix = tuck / (drive + tuck);
                Vector3 inner = Vector3.Lerp(style.pushFoot, style.inside, mix);
                Vector3 outer = Vector3.Lerp(style.leadFoot, style.outside, mix);
                wallLeg.PlaceInFlight(Body(inner), front + across * Mathf.Abs(inner.x), bend);
                freeLeg.PlaceInFlight(Body(outer), front - across * Mathf.Abs(outer.x), bend);
                SweepToward(side > 0 ? leftArm : rightArm, side > 0 ? leftHand : rightHand,
                    -across + front * .32f, style.armSweep * tuck);
            }

            // Once the shoulders turn upright, unwind towards the bar. The
            // existing preview and grip passes still own the actual contact.
            float ready = Mathf.Clamp01(style.unfold.Evaluate(phase)) * WallEase(-.95f, .08f, up.y);
            if (ready <= 0) return;
            Vector3 Run(Vector3 v) => root.right * (side * v.x) + Vector3.up * v.y + root.forward * v.z;
            var reach = Run(style.reach);
            float lead = ready + ready * (1 - ready) * style.handLead;
            float follow = ready - ready * (1 - ready) * style.handLead;
            ReachAcross(side < 0, Vector3.Reflect(reach, root.right), lead);
            ReachAcross(side > 0, reach, follow);
            freeLeg.PlaceInFlight(Run(style.trail), root.forward, ready);
        }
    }
}
