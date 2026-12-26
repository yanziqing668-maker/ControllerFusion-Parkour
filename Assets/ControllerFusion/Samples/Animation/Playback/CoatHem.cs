using UnityEngine;
using Unity.Profiling;

namespace ControllerFusion.Samples
{
    // Secondary motion only. Read the finished pose after WallContactPose (30).
    // Simulate bends in the hip frame, never the travel of the player across the city.
    [DefaultExecutionOrder(35)]
    internal sealed class CoatHem : MonoBehaviour
    {
        static readonly ProfilerMarker Sample = new ProfilerMarker(ProfilerCategory.Scripts, "ControllerFusion.CoatHem");

        struct Strip
        {
            internal SwingSpring upper, lower;
            internal Vector2 target;
            internal float clearance, heelLift;
        }

        readonly Strip[] strips = new Strip[CoatRig.Columns];
        SwingSpring fold, tail;
        internal Vector2 Stride { private get; set; }
        Animator animator;
        ControllerFusionPlayer player;
        MotionSet settings;
        FollowStyle style;
        CoatRig[] rig;
        Transform hip, leftThigh, rightThigh, leftKnee, rightKnee, leftAnkle, rightAnkle;
        Vector3 lastRoot, lastVelocity;
        Quaternion lastHip;
        bool live;
        int wallFrame = -1;
        Vector3 wallPoint, wallNormal;

        internal static CoatHem Attach(Animator animator, ControllerFusionPlayer player, MotionSet settings, FollowStyle style)
        {
            var hip = animator.GetBoneTransform(HumanBodyBones.Hips);
            var rig = hip ? CoatRig.Bind(hip) : null;
            if (rig == null) return null;
            var hem = animator.gameObject.AddComponent<CoatHem>();
            hem.animator = animator;
            hem.player = player;
            hem.settings = settings;
            hem.style = style;
            hem.hip = hip;
            hem.leftThigh = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            hem.rightThigh = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            hem.leftKnee = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            hem.rightKnee = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            hem.leftAnkle = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            hem.rightAnkle = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            hem.rig = rig;
            return hem;
        }

        internal void ObserveWall(Vector3 point, Vector3 normal)
        {
            wallFrame = Time.frameCount;
            wallPoint = point;
            wallNormal = normal;
        }

        internal void ClearPose()
        {
            wallFrame = -1;
            live = false;
            fold = tail = default;
            Stride = default;
            System.Array.Clear(strips, 0, strips.Length);
            if (rig != null) foreach (var column in rig) column.Restore();
        }

        void OnDisable() => ClearPose();

        void LateUpdate()
        {
            float weight = settings ? Mathf.Clamp01(settings.hemWeight) : 1;
            if (!animator || !animator.isActiveAndEnabled || !player || weight <= 0)
            {
                if (live) ClearPose();
                return;
            }
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            using var sample = Sample.Auto();
            Vector3 root = transform.position;
            if (live && (dt > .12f || (root - lastRoot).sqrMagnitude > 4)) ClearPose();

            var motion = player.Motion;
            var velocity = motion.Velocity;
            var current = hip.rotation;
            var inverse = Quaternion.Inverse(current);
            var turn = live ? inverse * lastHip : Quaternion.identity;
            var acceleration = live ? (velocity - lastVelocity) / dt : Vector3.zero;
            lastHip = current;
            lastRoot = root;
            lastVelocity = velocity;
            live = true;

            // Wind lifts the long centre panel. A change of direction carries
            // the corners out of phase. Fold the whole sheet in during inversions.
            float rush = Mathf.SmoothStep(0, 1, motion.PlanarSpeed / 10f);
            float upright = Mathf.SmoothStep(0, 1, (hip.up.y + .15f) / .93f);
            float room = .22f + .78f * upright;
            float lift = rush * (settings ? settings.hemLift : 35f);
            float pitch = Mathf.Clamp(lift - velocity.y * 1.55f +
                Mathf.Clamp(Vector3.Dot(acceleration, transform.forward) * .095f, -10, 10), 0, 48);
            float drift = -Mathf.Clamp(motion.LocalVelocity.x * 1.5f +
                Vector3.Dot(acceleration, transform.right) * .13f, -18, 18);
            var left = LegDeflection(inverse * (leftKnee.position - leftThigh.position), -1);
            var right = LegDeflection(inverse * (rightKnee.position - rightThigh.position), 1);
            var pose = player.MotionFrames.Current.Choice.Pose;
            Vector2 heel = default;
            if (pose == FrameCore.Pose.Sprinting)
            {
                // Only one heel can kick up behind the runner during a stride.
                var a = HeelSupport(inverse * (leftAnkle.position - hip.position));
                var b = HeelSupport(inverse * (rightAnkle.position - hip.position));
                heel = a.y > b.y ? a : b;
            }
            bool ground = pose is FrameCore.Pose.Sliding or FrameCore.Pose.Rolling
                or FrameCore.Pose.Sprinting or FrameCore.Pose.LightLanding;
            float height = ground ? hip.position.y - root.y : 2;
            Vector3 up = inverse * Vector3.up;
            bool wall = wallFrame == Time.frameCount;
            var normal = inverse * wallNormal;
            float gap = wall ? Vector3.Dot(hip.position - wallPoint, wallNormal) : 0;
            for (int i = 0; i < strips.Length; ++i)
            {
                var panel = rig[i];
                var tip = panel.RestTip;
                var lag = (turn * tip - tip) / dt;
                float side = panel.Side;
                var leg = Vector2.Lerp(left, right, Mathf.SmoothStep(0, 1, .5f + .9f * side));
                // A rapid backward kick can overtake a trailing spring. Support
                // the fabric close to the waist even during an inverted swing.
                // Spread part of the load across the centre seam.
                float support = Mathf.Max(leg.x, Mathf.Max(left.x, right.x) * (.8f - .65f * Mathf.Abs(side)));
                ref float clearance = ref strips[i].clearance;
                float bound = Mathf.Clamp((support - 10f) * 1.35f, 0, 56f);
                clearance = Mathf.MoveTowards(clearance, bound, (bound > clearance ? 500f : 210f) * dt);
                float trail = pitch * (1 - .29f * side * side) + Mathf.Clamp(-lag.z * 9, -19, 19);
                float sway = drift + side * rush * 6 + Mathf.Clamp(lag.x * 10, -20, 20);
                // Soft thigh clearance. Widen the opening only on the side
                // driving backwards. The legs themselves are read-only.
                trail = Mathf.Max(trail + leg.x * .38f, leg.x);
                sway += leg.y;
                if (wall)
                {
                    // Reuse the actual plane from the wall pose pass. The free
                    // edge can still fan out while the inside edge draws in.
                    float distance = gap + Vector3.Dot(tip, normal);
                    float near = Mathf.Clamp01((.23f - distance) / .22f);
                    sway = Mathf.Lerp(sway, normal.x * 15, near);
                    trail += 8 * near;
                }
                strips[i].target = new Vector2(Mathf.Clamp(trail, -4, 52), Mathf.Clamp(sway, -24, 24)) * room;
            }

            float rate = settings ? Mathf.Clamp(settings.hemResponse, .65f, 1.5f) : 1;
            // Bound integration steps at low frame rates. Read both neighbours
            // from their unsmoothed targets so evaluation order cannot bias a side.
            int steps = Mathf.CeilToInt(Mathf.Min(dt, .1f) * 120);
            float step = Mathf.Min(dt, .1f) / steps;
            // A shift of weight travels down the sheet. Keep the wave continuous
            // across the centre seam, with alternate corners lifting on each step.
            float swing = room * (settings ? settings.hemSwing : 1);
            for (int j = 0; j < steps; ++j)
            {
                fold.Step(Stride, 46 * rate, .67f, step);
                tail.Step(fold.angle, 32 * rate, .57f, step);
            }
            Stride = default;
            for (int i = 0; i < strips.Length; ++i)
            {
                ref var strip = ref strips[i];
                var adjacent = strips[Mathf.Max(i - 1, 0)].target + strips[Mathf.Min(i + 1, strips.Length - 1)].target;
                Vector2 goal = strip.target * .5f + adjacent * .25f;
                for (int j = 0; j < steps; ++j)
                {
                    strip.upper.Step(goal * .64f, 31 * rate, .84f, step);
                    strip.lower.Step(goal * .59f + strip.upper.angle * .78f, 18 * rate, .65f, step);
                }
                var upper = strip.upper.angle;
                var lower = strip.lower.angle;
                var panel = rig[i];
                float freedom = wall ? Mathf.SmoothStep(0, 1,
                    (gap + Vector3.Dot(panel.RestTip, normal) - .07f) / .31f) : 1;
                upper += Wave(fold.angle, panel.Side, normal.x, freedom, style.beltWave) * swing;
                lower += Wave(tail.angle, panel.Side, normal.x, freedom, style.edgeWave) * swing;
                // The cloth slides sideways over the raised boot. Find the
                // affected folds *after* the lateral wave, not by leg side.
                float heelTarget = 0;
                if (heel.y > 0)
                {
                    float x = panel.RestTip.x - .57f * panel.RestTip.y * Mathf.Sin(upper.y * Mathf.Deg2Rad);
                    float overlap = Mathf.InverseLerp(.23f, .065f, Mathf.Abs(x - heel.x));
                    heelTarget = heel.y * Mathf.SmoothStep(0, 1, overlap);
                }
                strip.heelLift = Mathf.MoveTowards(strip.heelLift, heelTarget, dt * (heelTarget > strip.heelLift ? 820 : 445));
                upper.x = Mathf.Max(upper.x, Mathf.Max(strip.clearance, strip.heelLift));
                lower.x = Mathf.Max(lower.x, Mathf.Max(strip.clearance * .78f, strip.heelLift));
                rig[i].Apply(upper * weight, lower * weight, up, height);
            }
        }

        // Return lateral position and the minimum bend to clear a folded shin.
        // Include the heel behind the ankle and fade out below the longest panel.
        static Vector2 HeelSupport(Vector3 ankle)
        {
            float raised = Mathf.SmoothStep(0, 1, (ankle.y + .62f) / .22f);
            float behind = Mathf.SmoothStep(0, 1, (-ankle.z - .11f) / .18f);
            float pitch = Mathf.Atan2(.065f - ankle.z, Mathf.Max(.1f, -ankle.y - .03f)) * Mathf.Rad2Deg;
            return new Vector2(ankle.x, Mathf.Clamp((pitch - 15) * 1.25f, 0, 52) * raised * behind);
        }

        static Vector2 Wave(Vector2 phase, float side, float normalX, float freedom,
            Vector3 angles)
        {
            float roll = phase.x * angles.x;
            if (roll * normalX < 0) roll *= freedom;
            return new Vector2(phase.y * angles.y + phase.x * side * angles.z, roll);
        }

        static Vector2 LegDeflection(Vector3 thigh, float side)
        {
            float back = Mathf.Atan2(-thigh.z, Mathf.Max(.06f, -thigh.y)) * Mathf.Rad2Deg;
            float open = Mathf.Max(0, side * thigh.x - .035f);
            return new Vector2(Mathf.Clamp(back - 12, 0, 55), side * Mathf.Min(12, open * 55));
        }
    }
}
