using UnityEngine;

namespace ControllerFusion.Samples
{
    internal sealed partial class GroundContact
    {
        // The Motor supplies the arc and keeps the original wall tangent. GripTransition
        // carries the actual last running pose into the first samples of this track.
        internal void CrossWall(int receivingSide, float progress, float strength)
        {
            if (strength <= 0 || receivingSide == 0 || !art.transfer.Configured) return;
            var style = art.transfer;
            float t = Mathf.Clamp01(progress);
            float key = style.timing.length > 1 ? style.timing.Evaluate(t) : 4 * t;
            TransferPose(receivingSide, style.Sample(key), Mathf.Clamp01(strength));
        }

        // A bar exit joins the same track at the open stride. Let the arm lead while
        // the approach distance, rather than a second clock, times the final step.
        internal void MeetWall(int side, float reach, float extend, float linkAge, float strength)
        {
            if (side == 0 || !art.transfer.Configured) return;
            var style = art.transfer;
            float spread = Mathf.Clamp01(style.release.Evaluate(linkAge));
            float weight = Mathf.Lerp(spread, 1, reach) * strength;
            if (weight <= 0) return;
            TransferPose(side, style.Sample(2 + reach + extend), weight);
        }

        private void TransferPose(int side, TransferStyle.Pose pose, float weight)
        {
            var toward = root.right * side;
            var ahead = root.forward;
            Vector3 World(Vector3 v) => toward * v.x + Vector3.up * v.y + ahead * v.z;

            // The source jump contains its own lift and a large turn on one mirror.
            // Aim the visible hip and shoulder lines in the run frame instead of
            // adding another twist on top. The grip and wall passes stay downstream.
            hips.position = Vector3.Lerp(hips.position, root.position + World(pose.center), weight);
            Align(hips, right.Thigh.position - left.Thigh.position, spine.position - hips.position, pose.pelvis);
            Align(spine, rightArm.position - leftArm.position,
                (rightArm.position + leftArm.position) * .5f - spine.position, pose.shoulders);

            bool r = side > 0;
            (r ? right : left).PlaceInFlight(World(pose.leadFoot), ahead + toward * pose.leadFoot.x, weight);
            (r ? left : right).PlaceInFlight(World(pose.pushFoot), ahead - toward * Mathf.Abs(pose.pushFoot.x), weight);
            ShapeArm(r, World(pose.leadHand), weight, true);
            ShapeArm(!r, World(pose.freeHand), weight, true);

            void Align(Transform bone, Vector3 span, Vector3 up, Vector3 angles)
            {
                var front = Vector3.Cross(span, up);
                if (front.sqrMagnitude < .000001f) return;
                var current = Quaternion.LookRotation(front, Vector3.Cross(front, span));
                var goal = root.rotation * Quaternion.Euler(angles.x, side * angles.y, side * angles.z);
                var turn = goal * Quaternion.Inverse(current);
                bone.rotation = Quaternion.Slerp(Quaternion.identity, turn, weight) * bone.rotation;
            }
        }

        // Bar approaches use metres. Transfer poses use fractions of measured arm length.
        private void ReachAcross(bool r, Vector3 offset, float weight) => ShapeArm(r, offset, weight, false);

        private void ShapeArm(bool r, Vector3 offset, float weight, bool relative)
        {
            if (weight <= 0 || offset.sqrMagnitude < .000001f) return;
            var arm = r ? rightArm : leftArm;
            var hand = r ? rightHand : leftHand;
            var elbow = r ? rightElbow : leftElbow;
            float length = Vector3.Distance(arm.position, elbow.position) + Vector3.Distance(elbow.position, hand.position);
            var direction = offset.normalized;
            float distance = Mathf.Clamp(relative ? offset.magnitude * length : offset.magnitude,
                length * .52f, length * .96f);

            // Solve one complete pose, then blend the joint angles. A straight line
            // between opposing wrist targets would fold the forearm onto the shoulder.
            var upper = arm.localRotation;
            var lower = elbow.localRotation;
            var outward = root.right * (r ? 1 : -1);
            var bend = outward * .65f - root.forward - Vector3.up * (.32f + Vector3.Dot(direction, root.forward));
            SolveChain(arm, elbow, hand, arm.position + direction * distance, false, bend.normalized, 1);
            arm.localRotation = Quaternion.Slerp(upper, arm.localRotation, weight);
            elbow.localRotation = Quaternion.Slerp(lower, elbow.localRotation, weight);
        }
    }
}
