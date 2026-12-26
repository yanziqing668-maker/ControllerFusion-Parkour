using UnityEngine;

namespace ControllerFusion.Samples
{
    internal sealed partial class GroundContact
    {
        // A short transfer accelerates through the bottom. The authored long swing
        // and buffered crest release keep their original shape.
        private static float ThroughSwing(float phase, float style)
        {
            float forward = Mathf.InverseLerp(.40f, .76f, Mathf.Cos(phase));
            return Mathf.SmoothStep(0, 1, forward) * (1 - Mathf.SmoothStep(0, 1, Mathf.Abs(style)));
        }

        // Called after SwingPose, only after this grip has made contact. Shape the
        // source of GripTransition so the outgoing pose includes the whole kick.
        internal void CrossbarMotion(GripTimeline.Pose pose, Vector3 point, float age, float style)
        {
            float drive = (float)pose.Extension;
            float weight = ThroughSwing((float)pose.Shoulder - .16f, style)
                * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.064f, .148f, age))
                * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.18f, .54f, drive))
                * (float)pose.Load;
            if (weight <= .001f) return;

            var span = root.right * CrossbarHalfSpan;
            var l = WristGoal(point - span, leftHand, leftKnuckle);
            var r = WristGoal(point + span, rightHand, rightKnuckle);
            var rail = (r - l).normalized;
            var pivot = (l + r) * .5f;
            var origin = hips.position;
            float strike = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.55f, .98f, drive));

            // Trail the feet on the downstroke, then turn the body about the line
            // through both wrist goals. This rotation alone preserves both reaches.
            var arc = Quaternion.AngleAxis(Mathf.Lerp(6, -9, strike) * weight, rail);
            hips.position = pivot + arc * (hips.position - pivot);
            hips.rotation = arc * hips.rotation;

            // Bank under the supporting shoulder. Keep a little bend in both elbows,
            // taking up the available slack along the pull toward the bar.
            var shoulders = (leftArm.position + rightArm.position) * .5f;
            var pull = (pivot - shoulders).normalized;
            var tangent = Vector3.Cross(rail, pull).normalized;
            var bank = Quaternion.AngleAxis((6 + 7 * strike) * weight, tangent);
            hips.position = shoulders + bank * (hips.position - shoulders);
            hips.rotation = bank * hips.rotation;
            float spare = Mathf.Min(BarSlack(leftArm, leftElbow, leftHand, l, pull),
                                    BarSlack(rightArm, rightElbow, rightHand, r, pull));
            hips.position -= pull * Mathf.Clamp(spare, -.045f * weight, .035f * weight);
            swingOffset += hips.position - origin;

            // Sweep the lead shoe up past the trailing knee. The trailing ankle
            // stays back and the knee remains flexed through the instant of release.
            var axis = Vector3.ProjectOnPlane(pivot - hips.position, rail).normalized;
            tangent = Vector3.Cross(rail, axis).normalized;
            left.Sweep(axis, tangent, rail, -1, Mathf.Lerp(.12f, .54f, strike),
                Mathf.Lerp(.72f, .81f, strike), weight);
            right.Sweep(axis, tangent, rail, 1, Mathf.Lerp(-.46f, -.26f, strike),
                Mathf.Lerp(.56f, .72f, strike), weight);
            left.Thigh.rotation = Quaternion.AngleAxis(-10 * weight, tangent) * left.Thigh.rotation;
            right.Thigh.rotation = Quaternion.AngleAxis(12 * weight, tangent) * right.Thigh.rotation;
        }

        // The same displacement along pull must be feasible for both arms.
        private static float BarSlack(Transform arm, Transform elbow, Transform hand, Vector3 goal, Vector3 pull)
        {
            float length = Vector3.Distance(arm.position, elbow.position)
                + Vector3.Distance(elbow.position, hand.position) - .008f;
            var delta = goal - arm.position;
            float axial = Vector3.Dot(delta, pull);
            return Mathf.Sqrt(Mathf.Max(0, length * length - delta.sqrMagnitude + axial * axial)) - axial;
        }

        // Short airborne links only. Play over the existing follow-through, before
        // the wrist speed guard, and give the full body back before the next catch.
        internal void CrossbarRelease(GripTimeline.Pose pose, float age, float style)
        {
            if (age <= 0 || age >= .30f) return;
            // Pose.Tail advances Shoulder by 1 - Residual after detachment.
            float departure = (float)pose.Shoulder - .16f - (1 - (float)pose.Residual);
            float weight = ThroughSwing(departure, style)
                * Mathf.SmoothStep(0, 1, age / .115f)
                * Mathf.SmoothStep(1, 0, (age - .13f) / .17f);
            if (weight <= .001f) return;

            var axis = root.right;
            var forward = root.forward;
            left.Thigh.rotation = Quaternion.AngleAxis(-9 * weight, forward)
                * Quaternion.AngleAxis(-17 * weight, axis) * left.Thigh.rotation;
            right.Thigh.rotation = Quaternion.AngleAxis(10 * weight, forward)
                * Quaternion.AngleAxis(13 * weight, axis) * right.Thigh.rotation;
            if (spine)
                spine.rotation = Quaternion.AngleAxis(-10 * weight, forward)
                    * Quaternion.AngleAxis(-8 * weight, axis) * spine.rotation;
            leftArm.rotation = Quaternion.AngleAxis(-11 * weight, forward) * leftArm.rotation;
            rightArm.rotation = Quaternion.AngleAxis(-7 * weight, forward) * rightArm.rotation;
        }
    }
}
