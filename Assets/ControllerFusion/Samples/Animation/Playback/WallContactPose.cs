using UnityEngine;

namespace ControllerFusion.Samples
{
    // Offsets, normals and bend history rotate with the runner, even on missed samples.
    internal struct WallContactTrack
    {
        public int Side { get; private set; }
        public Vector3 Offset { get; private set; }
        public Vector3 Normal { get; private set; }
        public float Weight => Mathf.SmoothStep(0f, 1f, phase);
        private float phase, missed;
        private Vector3 bend;

        public void Step(int action, bool hit, Vector3 offset, Vector3 normal, float dt)
        {
            bool running = action == -1 || action == 1;
            if (running && Side != action) this = default;
            if (running && hit)
            {
                // A hitch should not acquire the entire pose in a single frame.
                float step = Mathf.Min(dt, 1f / 30f);
                Offset = Side == 0 ? offset : Vector3.MoveTowards(Offset, offset, 2f * step);
                // Never smooth the hand through an approaching wall.
                Offset += normal * Mathf.Max(0f, Vector3.Dot(offset - Offset, normal));
                Normal = Side == 0 ? normal : Vector3.Lerp(Normal, normal, 1f - Mathf.Exp(-42f * step)).normalized;
                Side = action;
                phase = Mathf.Min(1f, phase + step / .12f);
                missed = 0f;
                return;
            }
            if (Side == 0) return;

            // Bridge a seam only while still running on this wall. Kicks release immediately.
            const float grace = .034f;
            float hold = running ? Mathf.Min(dt, grace - missed) : 0f;
            missed = running ? Mathf.Min(grace, missed + dt) : grace;
            phase = Mathf.Max(0f, phase - (dt - hold) / .075f);
            if (phase <= 0f) this = default;
        }

        public Vector3 Bend(Vector3 axis, float dt)
        {
            Vector3 hint = Vector3.ProjectOnPlane(new Vector3(0f, -1f, -.65f), axis);
            Vector3 prior = Vector3.ProjectOnPlane(bend, axis);
            if (hint.sqrMagnitude < .0025f)
                hint = prior.sqrMagnitude > .0001f ? prior : Vector3.ProjectOnPlane(Vector3.back, axis);
            if (prior.sqrMagnitude <= .0001f)
            {
                bend = hint.normalized;
                return bend;
            }

            // Keep the elbow in the solve plane when the pole crosses the reach axis.
            prior.Normalize();
            Vector3 tangent = Vector3.Cross(axis, prior);
            float angle = Mathf.Atan2(Vector3.Dot(hint, tangent), Vector3.Dot(hint, prior));
            float limit = 12f * Mathf.Min(dt, 1f / 30f);
            angle = Mathf.Clamp(angle, -limit, limit);
            bend = prior * Mathf.Cos(angle) + tangent * Mathf.Sin(angle);
            return bend;
        }
    }

    // Run after the preview has aligned the pelvis and feet, independently of the camera.
    [DefaultExecutionOrder(30)]
    internal sealed class WallContactPose : MonoBehaviour
    {
        private static readonly int Action = Animator.StringToHash("WallAction");
        private ControllerFusionPlayer player;
        private Animator animator;
        private Transform spine, leftArm, rightArm;
        private WallContactTrack track;

        private void Awake()
        {
            player = GetComponent<ControllerFusionPlayer>();
            animator = GetComponent<Animator>();
            spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            leftArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            rightArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        }

        private void ReachWall()
        {
            int action = animator.GetInteger(Action);
            bool running = action == -1 || action == 1;
            if (!running && track.Side == 0) return;
            bool contact = false;
            Vector3 offset = default, surfaceNormal = default;
            Quaternion rotation = transform.rotation;
            Quaternion inverse = Quaternion.Inverse(rotation);
            if (running)
            {
                var shoulder = action < 0 ? leftArm : rightArm;
                Vector3 origin = shoulder.position - transform.forward * 0.07f;
                origin.y = shoulder.position.y - 0.07f;
                // Follow the actual surface, including a lower edge, without reaching over empty space.
                for (int i = 0; i < 3; i++, origin.y -= 0.14f)
                {
                    if (!Physics.Raycast(origin, transform.right * action, out var hit, 0.82f,
                        player.LayerData.GroundLayer, QueryTriggerInteraction.Ignore) ||
                        !hit.collider.TryGetComponent<WallTraversalSurface>(out _) ||
                        Mathf.Abs(hit.normal.y) >= 0.26f) continue;
                    surfaceNormal = inverse * hit.normal;
                    offset = inverse * (hit.point - shoulder.position) + surfaceNormal * .075f;
                    contact = true;
                    break;
                }
            }
            track.Step(action, contact, offset, surfaceNormal, Time.deltaTime);
            int side = track.Side;
            if (side == 0) return;
            float weight = track.Weight;

            // Two-bone solve after ankle clearance has moved the visual pelvis.
            var arm = side < 0 ? leftArm : rightArm;
            var elbow = animator.GetBoneTransform(side < 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            var hand = animator.GetBoneTransform(side < 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            var finger = animator.GetBoneTransform(side < 0 ? HumanBodyBones.LeftMiddleDistal : HumanBodyBones.RightMiddleDistal);
            float upper = Vector3.Distance(arm.position, elbow.position);
            float lower = Vector3.Distance(elbow.position, hand.position);
            // Lead with the shoulder when the ankle correction leaves the wall beyond arm length.
            Vector3 target = arm.position + rotation * track.Offset;
            Vector3 normal = rotation * track.Normal;
            float gap = Vector3.Dot(arm.position - target, normal) - upper - lower;
            float tilt = Mathf.Clamp(gap * 100f + 8f, 0f, 18f) * weight;
            if (spine)
                spine.rotation = Quaternion.AngleAxis(tilt, Vector3.Cross(Vector3.up, -normal)) * spine.rotation;
            var reach = target - arm.position;
            float length = reach.magnitude;
            if (length < 0.001f) return;

            Vector3 axis = reach / length;
            float d = Mathf.Clamp(length, Mathf.Abs(upper - lower) + 0.001f, (upper + lower) * 0.98f);
            float along = (upper * upper + d * d - lower * lower) / (2f * d);
            Vector3 bend = rotation * track.Bend(inverse * axis, Time.deltaTime);
            Vector3 joint = axis * along + bend * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
            Quaternion startArm = arm.localRotation, startElbow = elbow.localRotation, startHand = hand.localRotation;
            arm.rotation = Quaternion.FromToRotation(elbow.position - arm.position, joint) * arm.rotation;

            elbow.rotation = Quaternion.FromToRotation(hand.position - elbow.position, axis * d - joint) * elbow.rotation;
            if (finger)
            {
                Vector3 slide = Vector3.ProjectOnPlane(transform.forward - Vector3.up * 0.3f, normal);
                Vector3 fingers = finger.position - hand.position;
                float depth = Vector3.Dot(hand.position - target, normal) + 0.055f;
                float toward = Mathf.Clamp01(depth / Mathf.Max(0.001f, fingers.magnitude));
                Vector3 aim = slide.normalized * Mathf.Sqrt(1f - toward * toward) - normal * toward;
                hand.rotation = Quaternion.FromToRotation(fingers, aim) * hand.rotation;
            }
            hand.localRotation = Quaternion.Slerp(startHand, hand.localRotation, weight);
            elbow.localRotation = Quaternion.Slerp(startElbow, elbow.localRotation, weight);
            arm.localRotation = Quaternion.Slerp(startArm, arm.localRotation, weight);
        }
        private void LateUpdate()
        {
            if (!animator.isActiveAndEnabled) track = default;
            else if (Time.deltaTime > 0f) ReachWall();
        }

        private void OnDisable() => track = default;
    }
}
