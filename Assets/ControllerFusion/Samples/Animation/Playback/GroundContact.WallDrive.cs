using UnityEngine;

namespace ControllerFusion.Samples
{
    internal sealed partial class GroundContact
    {
        private int driveAction;
        private float wallSettle, kickAge;

        internal bool WallDriveActive => driveAction != 0;

        internal void ResetWallDrive()
        {
            driveAction = 0;
            wallSettle = kickAge = 0f;
            wallLoad = counterSwing = 0f;
        }

        // Apply after the launch-pose cache and ankle clearance, before the wall hand solve.
        internal void WallDrive(int action, float dt, bool falling, Vector3 point, Vector3 normal, bool directedFlight)
        {
            bool running = action == -1 || action == 1;
            bool releasing = action == 0 && falling && Mathf.Abs(driveAction) == 1;
            if (!running && !releasing && action != -2 && action != 2)
            {
                ResetWallDrive();
                return;
            }
            if (dt <= 0f) return;

            if (releasing)
            {
                wallSettle = Mathf.Max(0f, wallSettle - dt / .085f);
                if (wallSettle <= 0f) { ResetWallDrive(); return; }
                action = driveAction;
                running = true;
            }
            int side = action < 0 ? -1 : 1;
            if (action != driveAction)
            {
                // Carry the last loaded stride only into a kick off that very wall.
                if (running || driveAction != side) ResetWallDrive();
                driveAction = action;
                kickAge = 0f;
            }
            else if (!running) kickAge += dt;
            if (running && !releasing)
            {
                ReadWallStride(side, point, normal, dt);
                wallSettle = Mathf.Min(1f, wallSettle + dt / .16f);
            }

            float settle = Mathf.SmoothStep(0f, 1f, wallSettle);
            float pressure = settle * wallLoad * (1f - WallEase(0f, .085f, kickAge));
            float brace = settle * (1f - WallEase(0f, .12f, kickAge));
            if (brace > 0f)
            {
                FollowWallStride(side, brace);
                var style = art.wall;
                float lean = style.brace.x * brace + style.brace.y * pressure;
                spine.rotation = Quaternion.AngleAxis(side * style.supportTurn * pressure, Vector3.up)
                    * Quaternion.AngleAxis(-side * lean, root.forward) * spine.rotation;
            }

            if (!running) KickOffWall(side, directedFlight);
        }

        private void KickOffWall(int side, bool directedFlight)
        {
            var style = art.wall;
            var kick = style.kick;
            float delay = art.handoff.pushOff / 3f;
            if (kick.length < 2 || kickAge >= kick[kick.length - 1].time + delay) return;
            Vector3 toward = root.right * side;
            Vector3 forward = root.forward;
            // Open the shoulder first and let the hips follow. A linked flight
            // owns the remaining turn, arm reach and knee split.
            float shoulder = Pulse(kickAge);
            float pelvis = Pulse(kickAge - delay);
            hips.position -= toward * (style.kickShift * shoulder);
            hips.rotation = Quaternion.AngleAxis(-side * style.kickTurn.x * pelvis, Vector3.up) * hips.rotation;
            float turn = style.kickTurn.z * pelvis - style.kickTurn.y * shoulder;
            spine.rotation = Quaternion.AngleAxis(side * turn, Vector3.up) * spine.rotation;
            if (directedFlight) return;

            Leg wallLeg = side < 0 ? left : right;
            Leg outsideLeg = side < 0 ? right : left;
            float stride = Vector3.Dot(wallLeg.Foot.position - outsideLeg.Foot.position, forward);
            float depth = Mathf.Lerp(1f, .2f, WallEase(.08f, .56f, stride));
            Vector3 diagonal = toward * .75f + forward * depth;
            float split = Pulse(kickAge - .5f * delay);
            SweepToward(wallLeg.Thigh, wallLeg.Foot, diagonal, style.kickLegs.x * split);
            SweepToward(outsideLeg.Thigh, outsideLeg.Foot, -diagonal, style.kickLegs.y * split);
            SweepToward(side < 0 ? rightArm : leftArm, side < 0 ? rightHand : leftHand,
                forward - toward * .85f, style.kickArms.y * split);
            SweepToward(side < 0 ? leftArm : rightArm, side < 0 ? leftHand : rightHand,
                toward - forward, style.kickArms.x * pelvis);

            float Pulse(float seconds) => seconds > 0 ? Mathf.Clamp01(kick.Evaluate(seconds)) : 0;
        }

        private static float WallEase(float start, float end, float time) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, time));

        // Bound the extra swing, including when a rotating limb passes through the aim axis.
        private static void SweepToward(Transform joint, Transform tip, Vector3 direction, float degrees)
        {
            if (degrees <= .001f) return;
            Vector3 axis = Vector3.Cross((tip.position - joint.position).normalized, direction.normalized);
            float length = axis.magnitude;
            if (length > .001f)
                joint.rotation = Quaternion.AngleAxis(degrees * length, axis / length) * joint.rotation;
        }
    }
}
