using UnityEngine;

namespace ControllerFusion.Samples
{
    internal sealed partial class GroundContact
    {
        // End of HoldPole, after PoleHand. The short relay keeps both original ankle targets.
        private void PoleOrbit(bool useRight, Vector3 inward, float age, float phase, float drive,
            float weight, Vector3 lower, Vector3 upper, float leftFold, float rightFold)
        {
            // GripAge includes the render remainder of a fixed step. Leave the first
            // 26 samples at 60 Hz intact, even with a 20 ms remainder on the first one.
            float blend = Mathf.SmoothStep(0f, 1f, (age - .46f) / .23f) * weight;
            if (blend > 0f && inward.sqrMagnitude > .9f)
            {
                // Hip is continuous travel in radians. Lead the feet with the torso;
                // don't restart a time loop when the player holds for another turn.
                float load = OrbitFold(phase - 4.15f);
                float knee = OrbitFold(phase - 4.54f);
                float heel = OrbitFold(phase - 5.12f);
                float exit = Mathf.Clamp01(drive);
                Vector3 outward = -inward;
                Vector3 tangent = root.forward;
                OrbitBody(useRight, inward, tangent, load, exit, blend);

                // The free knee gathers first. The pole-side boot continues behind
                // it before folding, then sweeps into the long line a beat later.
                Vector3 trail = outward - Vector3.up * (.25f + .66f * heel)
                    - tangent * (.18f + .59f * heel);
                Vector3 lead = outward + Vector3.up * (.14f + .15f * knee)
                    + tangent * (.27f + .75f * knee);
                trail = Vector3.Lerp(trail, outward * .77f - Vector3.up * .85f - tangent * .65f, exit);
                lead = Vector3.Lerp(lead, outward * .62f - Vector3.up * .10f + tangent * 1.05f, exit);
                lower = Vector3.Slerp(lower, trail.normalized, blend);
                upper = Vector3.Slerp(upper, lead.normalized, blend);

                // Fractions of the measured thigh + shin length. No ankle translation.
                float trailingFold = Mathf.Lerp(.045f + .26f * heel, .15f, exit);
                float leadingFold = Mathf.Lerp(.025f + .455f * knee, .36f, exit);
                leftFold = Mathf.Lerp(leftFold, useRight ? leadingFold : trailingFold, blend);
                rightFold = Mathf.Lerp(rightFold, useRight ? trailingFold : leadingFold, blend);
            }

            left.Trail(useRight ? upper : lower, root.forward, weight, leftFold);
            right.Trail(useRight ? lower : upper, root.forward, weight, rightFold);
        }

        private static float OrbitFold(float angle)
        {
            return Mathf.SmoothStep(0f, 1f, .5f + .5f * Mathf.Cos(angle));
        }

        private void OrbitBody(bool useRight, Vector3 inward, Vector3 tangent, float load, float exit, float blend)
        {
            var support = useRight ? rightArm : leftArm;
            var free = useRight ? leftArm : rightArm;
            var hand = useRight ? leftHand : rightHand;
            var anchor = support.position;
            var bearing = support.rotation;
            var torso = (anchor + free.position) * .5f - hips.position;
            if (torso.sqrMagnitude < .001f) return;

            // Swing the rib cage down under the fixed shoulder, then flatten the
            // whole silhouette outward. Let the pelvis move ahead of the chest at launch.
            var up = inward + Vector3.up * (.055f + .91f * load)
                + tangent * (.48f * load - .10f);
            up = Vector3.Lerp(up, inward + Vector3.up * .64f - tangent * .48f, exit);
            var arc = Quaternion.FromToRotation(torso, up);
            arc = Quaternion.RotateTowards(Quaternion.identity, arc, 38f);
            var gaze = head ? head.rotation : Quaternion.identity;
            hips.rotation = Quaternion.Slerp(Quaternion.identity, arc, blend) * hips.rotation;
            if (spine)
            {
                float twist = (useRight ? 1f : -1f) * (11f * load - 5f - 8f * exit);
                spine.rotation = Quaternion.AngleAxis(blend * twist, up.normalized) * spine.rotation;
            }

            // Restore the solved shoulder's world position and orientation through
            // the pelvis and upper-arm rotations only. Its elbow, wrist and fingers
            // inherit exactly the original pole solution, including the wrist offset.
            var offset = anchor - support.position;
            hips.position += offset;
            swingOffset += offset;
            support.rotation = bearing;
            if (head) head.rotation = Quaternion.Slerp(head.rotation, gaze, .68f * blend);

            // Sweep the opposite arm from a wide counterbalance to a forward reach.
            // Swing the existing chain as a unit so its elbow bend stays intact.
            var reach = -inward * (.68f - .42f * load) + Vector3.up * (.79f - .24f * load)
                - tangent * (.26f + .59f * load);
            reach = Vector3.Lerp(reach, -inward * .32f + tangent * .89f + Vector3.up * .57f, exit);
            var sweep = Quaternion.FromToRotation(hand.position - free.position, reach);
            sweep = Quaternion.RotateTowards(Quaternion.identity, sweep, 82f);
            free.rotation = Quaternion.Slerp(Quaternion.identity, sweep, blend) * free.rotation;
        }
    }
}
