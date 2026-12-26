using UnityEngine;

namespace ControllerFusion.Samples
{
    internal sealed partial class GroundContact
    {
        // Before EaseTransition so the next jump or brake carries the displayed arms.
        // The sampled feet and upper arms are the clock, including the dash-to-run cut.
        internal void ShapeSprint(FrameCore.Pose state, float speed, bool clear)
        {
            var style = art.sprint;
            float dt = Time.deltaTime;
            bool running = state == FrameCore.Pose.Dashing || state == FrameCore.Pose.Sprinting ||
                state == FrameCore.Pose.Running;
            if (style.weight <= 0 || !clear || !running || !spine || !(dt > 0 && dt <= .1f) ||
                float.IsNaN(speed) || float.IsInfinity(speed))
            {
                stride.drive = stride.forearm = 0;
                return;
            }

            float power = Mathf.Clamp01(style.drive?.Evaluate(speed) ?? 0);
            stride.drive = Mathf.MoveTowards(stride.drive, power, dt / Mathf.Max(.001f, style.takeUp));
            float weight = stride.drive * style.weight;
            if (weight <= 0) return;

            var forward = root.forward;
            var rightAxis = root.right;
            var up = root.up;
            var torso = (leftArm.position + rightArm.position) * .5f - hips.position;
            float pitch = Mathf.Atan2(Vector3.Dot(torso, forward), Vector3.Dot(torso, up)) * Mathf.Rad2Deg;
            var level = Quaternion.AngleAxis(-pitch, rightAxis);
            var shoulders = level * (rightArm.position - leftArm.position);
            float yaw = Mathf.Atan2(-Vector3.Dot(shoulders, forward), Vector3.Dot(shoulders, rightAxis)) * Mathf.Rad2Deg;

            // Positive beat means left shoe and right elbow forward. During clip
            // blends the heels can cross early, so retain the authored arm timing.
            float lead = Vector3.Dot(left.Foot.position - right.Foot.position, forward);
            float feet = Mathf.Clamp(lead / Mathf.Max(.01f, style.fullStride), -1, 1);
            var arms = (rightElbow.position - rightArm.position).normalized -
                (leftElbow.position - leftArm.position).normalized;
            float beat = Mathf.Lerp(feet, .5f * Vector3.Dot(level * arms, forward), .45f);
            float follow = 1 - Mathf.Exp(-dt / Mathf.Max(.001f, style.forearmLag));
            stride.forearm = Mathf.Lerp(stride.forearm, beat, follow);

            // Resolve twist in the upright frame. Rolling the already pitched
            // shoulders in world space would lift the recovering elbow twice.
            float targetPitch = Mathf.Lerp(style.pitch * .5f, style.pitch, stride.drive);
            float bend = Mathf.Clamp(targetPitch - pitch, -18, 18) * weight;
            float turn = Mathf.Clamp(-style.twist * beat - yaw, -32, 32) * weight * .72f;
            var correction = Quaternion.AngleAxis(pitch + bend, rightAxis) *
                Quaternion.AngleAxis(turn, up) * level;
            var chestTurn = chest ? Quaternion.Slerp(Quaternion.identity, correction, .32f) : Quaternion.identity;
            spine.rotation = Quaternion.Inverse(chestTurn) * correction * spine.rotation;
            if (chest) chest.rotation = chestTurn * chest.rotation;
            var gaze = neck ? neck : head;
            if (gaze) gaze.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Inverse(correction), .7f) * gaze.rotation;

            SprintArm(leftArm, leftElbow, leftHand, -1, -beat, weight, style);
            SprintArm(rightArm, rightElbow, rightHand, 1, beat, weight, style);
        }

        private void SprintArm(Transform arm, Transform elbow, Transform hand, int side,
            float beat, float weight, SprintStyle style)
        {
            // Angle from vertical down. The trailing elbow opens out past the
            // jacket, the leading wrist follows on its own side below the collar.
            float front = (1 + beat) * .5f;
            float handFront = (1 + side * stride.forearm) * .5f;
            float swing = Mathf.Lerp(-style.backswing, style.forwardSwing, front);
            float width = Mathf.Clamp(style.elbowArc.Evaluate(beat), 0, 45);
            float forearm = Mathf.Lerp(-style.backswing + Mathf.Clamp(style.elbowBend.x, 30, 80),
                style.forwardSwing + Mathf.Clamp(style.elbowBend.y, 70, 110), handFront);
            Aim(arm, elbow, swing, width);
            Aim(elbow, hand, forearm, -width * handFront);

            void Aim(Transform bone, Transform tip, float angle, float spread)
            {
                var arc = Quaternion.AngleAxis(-angle, root.right) * -root.up;
                var direction = arc + root.right * (side * Mathf.Tan(spread * Mathf.Deg2Rad));
                var rotation = Quaternion.FromToRotation(tip.position - bone.position, direction);
                bone.rotation = Quaternion.Slerp(Quaternion.identity, rotation, weight) * bone.rotation;
            }
        }
    }
}
