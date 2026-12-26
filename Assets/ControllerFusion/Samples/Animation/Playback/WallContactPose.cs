using UnityEngine;

namespace ControllerFusion.Samples
{
    // Run after the preview has aligned the pelvis and feet, independently of the camera.
    [DefaultExecutionOrder(30)]
    internal sealed class WallContactPose : MonoBehaviour
    {
        private static readonly int Action = Animator.StringToHash("WallAction");
        private static readonly int Sprint = Animator.StringToHash("IsSprinting");
        private ControllerFusionPlayer player;
        private Animator animator;
        private Transform spine, leftArm, rightArm;
        private float lean, weight;
        private int side;
        private Vector3 target, normal, relativeTarget;

        private void Awake()
        {
            player = GetComponent<ControllerFusionPlayer>();
            animator = GetComponent<Animator>();
            spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            leftArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            rightArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        }

        private void Update()
        {
            bool sprinting = animator.GetBool(Sprint) && animator.GetInteger(Action) == 0;
            float rush = sprinting ? Mathf.InverseLerp(5f, 8.5f, player.Motion.PlanarSpeed) : 0f;
            lean = Mathf.Lerp(lean, rush, 1f - Mathf.Exp(-9f * Time.deltaTime));
        }

        private void ReachWall()
        {
            int action = animator.GetInteger(Action);
            bool contact = false;
            if (Mathf.Abs(action) == 1)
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
                    if (side != action) weight = 0f;
                    side = action;
                    normal = hit.normal;
                    target = hit.point + normal * 0.075f;
                    relativeTarget = target - shoulder.position;
                    contact = true;
                    break;
                }
            }
            weight = Mathf.MoveTowards(weight, contact ? 1f : 0f, Time.deltaTime / (contact ? 0.12f : 0.075f));
            if (weight <= 0f) return;

            // Two-bone solve after ankle clearance has moved the visual pelvis.
            var arm = side < 0 ? leftArm : rightArm;
            var elbow = animator.GetBoneTransform(side < 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            var hand = animator.GetBoneTransform(side < 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            var finger = animator.GetBoneTransform(side < 0 ? HumanBodyBones.LeftMiddleDistal : HumanBodyBones.RightMiddleDistal);
            float upper = Vector3.Distance(arm.position, elbow.position);
            float lower = Vector3.Distance(elbow.position, hand.position);
            // Lead with the shoulder when the ankle correction leaves the wall beyond arm length.
            if (!contact) target = arm.position + relativeTarget;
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
            Vector3 bend = Vector3.ProjectOnPlane(-transform.forward * 0.65f - Vector3.up, axis).normalized;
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
            if (Time.deltaTime > 0f && animator.isActiveAndEnabled) ReachWall();
            if (lean > 0.001f && Time.deltaTime > 0f && spine)
                spine.rotation = Quaternion.AngleAxis(lean * 10f, transform.right) * spine.rotation;
        }

        private void OnDisable() => weight = lean = 0f;
    }
}
