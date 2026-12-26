using UnityEngine;

namespace ControllerFusion.Samples
{
    internal sealed partial class GroundContact
    {
        private float wallLoad, counterSwing;

        // Read the animated stride in the plane of the wall. The clip owns the
        // entire leg chain, including the mirrored foot roll and the recovery knee.
        private void ReadWallStride(int side, Vector3 point, Vector3 normal, float dt)
        {
            Vector3 toward = root.right * side;
            bool supported = normal.sqrMagnitude > .5f && Vector3.Dot(normal, toward) < -.6f;
            if (supported) toward = -normal;
            Vector3 forward = root.forward;
            Vector3 l = left.Foot.position - hips.position;
            Vector3 r = right.Foot.position - hips.position;
            float distance = Vector3.Dot(point - hips.position, toward);
            float load = supported ? Mathf.Max(StepPressure(l), StepPressure(r)) : 0;
            float swing = side * Vector3.Dot(r - l, forward);
            float response = 1f - Mathf.Exp(-32f * dt);
            wallLoad = Mathf.Lerp(wallLoad, load, response);
            counterSwing = Mathf.Lerp(counterSwing, Mathf.Clamp(swing / .57f, -1f, 1f), response);

            // The supporting boot passes under the hips, then peels away behind
            // the runner. Do not count the tucked recovery heel as a second push.
            float StepPressure(Vector3 ankle)
            {
                float gap = distance - Vector3.Dot(ankle, toward);
                return (1f - WallEase(.065f, .26f, gap)) *
                    WallEase(-.55f, -.13f, Vector3.Dot(ankle, forward));
            }
        }

        private void FollowWallStride(int side, float strength)
        {
            // Let the body yield over a step and rebound into the free phase.
            // Translate the pose as a unit. Never steer a knee or flatten a boot
            // just to keep a world-space point stationary.
            var style = art.wall;
            float support = strength * wallLoad;
            float flight = strength - support;
            hips.position += Vector3.up * (style.stepHeight.Evaluate(wallLoad) * strength)
                - root.right * (side * style.rebound * flight)
                + root.forward * (style.supportAdvance * support);

            float swing = strength * counterSwing;
            spine.rotation = Quaternion.AngleAxis(side * style.shoulderTurn * swing, Vector3.up) * spine.rotation;
            var free = side < 0 ? rightArm : leftArm;
            free.rotation = Quaternion.AngleAxis(-style.freeArmSweep * swing, root.right) * free.rotation;
        }
    }
}
