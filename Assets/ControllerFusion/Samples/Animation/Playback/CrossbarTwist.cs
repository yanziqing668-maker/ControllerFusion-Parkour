using UnityEngine;

namespace ControllerFusion.Samples
{
    // At full extension the elbow's projection can change sides in one frame.
    // Correct only rotation around the shoulder-to-wrist axis, never the wrist goal.
    internal struct CrossbarTwist
    {
        private Vector3 lastAxis;
        private Quaternion lastRotation;
        private long life;
        private bool settling;

        internal void Apply(Transform arm, Transform elbow, Transform hand, long gripLife)
        {
            var reach = hand.position - arm.position;
            float length = Vector3.Distance(arm.position, elbow.position) + Vector3.Distance(elbow.position, hand.position);
            var rotation = Limit(gripLife, reach.normalized, arm.rotation, reach.magnitude >= .97f * length, Time.deltaTime);
            if (!settling) return;
            var palm = hand.rotation;
            arm.rotation = rotation;
            hand.rotation = palm;
        }

        internal Quaternion Limit(long gripLife, Vector3 axis, Quaternion target, bool extended, float dt)
        {
            bool track = life == gripLife && (extended || settling) && Vector3.Dot(lastAxis, axis) > 0;
            settling = false;
            if (track)
            {
                var carried = Quaternion.FromToRotation(lastAxis, axis) * lastRotation;
                var difference = carried * Quaternion.Inverse(target);
                float s = Vector3.Dot(new Vector3(difference.x, difference.y, difference.z), axis);
                if (s * s + difference.w * difference.w > .000001f)
                {
                    float angle = Mathf.DeltaAngle(0, 2 * Mathf.Atan2(s, difference.w) * Mathf.Rad2Deg);
                    float limit = 2700f * dt;
                    if (Mathf.Abs(angle) > limit)
                    {
                        target = Quaternion.AngleAxis(angle - Mathf.Sign(angle) * limit, axis) * target;
                        settling = true;
                    }
                }
            }
            life = gripLife;
            lastAxis = axis;
            lastRotation = target;
            return target;
        }
    }
}
