using UnityEngine;

namespace ControllerFusion
{
    public enum FootIKMode { GroundedSole, TerrainRelative }
    /// <summary>Contact curves drive the Humanoid two-bone leg solver. Never moves the physics root.</summary>
    [RequireComponent(typeof(Animator))]
    public sealed class HumanoidFootIK : MonoBehaviour
    {
        public const string LeftContactParameter = "FootContactL";
        public const string RightContactParameter = "FootContactR";

        [SerializeField] private LayerMask groundLayers;
        [SerializeField] private bool ikEnabled = true;
        [SerializeField, Range(0f, 1f)] private float strength = 1f;
        [SerializeField] private float rayStartHeight = 0.45f;
        [SerializeField] private float maxFootCorrection = 0.3f;
        [SerializeField] private float maxPelvisDrop = 0.18f;
        [SerializeField] private float blendSpeed = 12f;
        [Header("Grounded sole solver")]
        [SerializeField] private FootIKMode solverMode;
        [SerializeField, Min(0f)] private float soleClearance = 0.004f;
        [SerializeField, Range(0f, 45f)] private float maximumFootTilt = 35f;
        [SerializeField, Min(0f)] private float toeProbeDistance = 0.12f;
        [SerializeField, Min(0f)] private float maxPelvisRise = 0.06f;
        [Header("Support contact")]
        [SerializeField, Min(0.01f)] private float plantDriftDistance = 0.3f;
        [SerializeField, Min(0f)] private float maxPlanarCorrection = 0.04f;
        [SerializeField, Min(0.1f)] private float maximumFootLiftSpeed = 1.5f;

        public bool IKEnabled { get => ikEnabled; set => ikEnabled = value; }
        public LayerMask GroundLayers { get => groundLayers; set => groundLayers = value; }
        public bool SupportAllowed { get; set; }
        public float LeftContact { get; private set; }
        public float RightContact { get; private set; }
        public float LeftWeight => left.weight;
        public float RightWeight => right.weight;
        public float PelvisOffset { get; private set; }
        public FootIKMode SolverMode { get => solverMode; set => solverMode = value; }

        private static readonly int LeftContactHash = Animator.StringToHash(LeftContactParameter);
        private static readonly int RightContactHash = Animator.StringToHash(RightContactParameter);
        private Animator animator;
        private float referenceGroundHeight;
        private FootIKMode previousMode;
        private Vector3 previousRoot;
        private int previousFrame = -1;
        private bool hadSupport;
        private readonly Foot left = new Foot(AvatarIKGoal.LeftFoot);
        private readonly Foot right = new Foot(AvatarIKGoal.RightFoot);

        private sealed class Foot
        {
            public readonly AvatarIKGoal goal;
            public float weight;
            public float heightCorrection;
            public float terrainOffset;
            public Vector3 normal = Vector3.up;
            public Vector3 position;
            public Quaternion rotation;
            public bool hasTarget;
            public bool planted;
            public bool plantReleased;
            public Vector3 plantPoint;
            public Vector3 plantForward;
            public Collider plantCollider;
            public Foot(AvatarIKGoal goal) { this.goal = goal; }
        }

        private void Awake()
        {
            animator = GetComponent<Animator>();
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (layerIndex != 0 || !animator.isHuman) return;

            LeftContact = Mathf.Clamp01(animator.GetFloat(LeftContactHash));
            RightContact = Mathf.Clamp01(animator.GetFloat(RightContactHash));
            bool active = ikEnabled && SupportAllowed && strength > 0.001f;
            Vector3 root = transform.position;
            bool reset = previousMode != solverMode || !hadSupport || previousFrame < Time.frameCount - 1 ||
                (root - previousRoot).sqrMagnitude > 0.25f;
            if (reset)
            {
                Release(left);
                Release(right);
                PelvisOffset = 0f;
            }
            float rootRise = reset ? 0f : root.y - previousRoot.y;
            previousMode = solverMode;
            previousRoot = root;
            previousFrame = Time.frameCount;
            hadSupport = active;
            if (!active)
            {
                Release(left);
                Release(right);
                PelvisOffset = 0f;
                hadSupport = false;
                return;
            }

            RaycastHit centerHit;
            if (!Physics.Raycast(transform.position + Vector3.up * rayStartHeight, Vector3.down,
                out centerHit, rayStartHeight + maxFootCorrection, groundLayers, QueryTriggerInteraction.Ignore))
            {
                Release(left);
                Release(right);
                PelvisOffset = 0f;
                hadSupport = false;
                return;
            }
            referenceGroundHeight = centerHit.point.y;

            if (solverMode == FootIKMode.TerrainRelative)
            {
                SolveContact(left, LeftContact, animator.leftFeetBottomHeight);
                SolveContact(right, RightContact, animator.rightFeetBottomHeight);
            }
            else
            {
                SolveSole(left, LeftContact, animator.leftFeetBottomHeight);
                SolveSole(right, RightContact, animator.rightFeetBottomHeight);
            }

            // Only lower the visual body for a supporting foot. A high step must not lift the physics root.
            float desiredPelvis;
            if (solverMode == FootIKMode.GroundedSole)
            {
                // Choose a support correction, then blend once. The two contact curves must not
                // independently pump the body when support changes from one foot to the other.
                float support = Mathf.Max(left.weight, right.weight);
                float correction = Mathf.Min(0f, Mathf.Min(left.weight > 0.1f ? left.heightCorrection : 0f,
                    right.weight > 0.1f ? right.heightCorrection : 0f));
                desiredPelvis = Mathf.Max(-maxPelvisDrop, correction * support);
                // Rebase history as the Motor climbs a step, keeping visual body motion continuous.
                PelvisOffset = Mathf.Clamp(PelvisOffset - rootRise, -maxPelvisDrop, maxPelvisRise);
            }
            else
            {
                float correction = Mathf.Min(left.heightCorrection * left.weight,
                    right.heightCorrection * right.weight);
                desiredPelvis = Mathf.Max(-maxPelvisDrop, Mathf.Min(0f, correction));
            }
            PelvisOffset = Mathf.Lerp(PelvisOffset, desiredPelvis, 1f - Mathf.Exp(-blendSpeed * Time.deltaTime));
            animator.bodyPosition += Vector3.up * PelvisOffset;
            Apply(left);
            Apply(right);
        }

        private void SolveSole(Foot foot, float contact, float soleHeight)
        {
            // Re-arm planar correction only after toe-off. A drift/turn release must not
            // restart its anchor every frame while the same broad contact curve is high.
            if (contact < 0.35f)
            {
                foot.planted = false;
                foot.plantReleased = false;
            }
            if (contact * strength <= 0.001f)
            {
                Release(foot);
                return;
            }
            Vector3 animatedPosition = animator.GetIKPosition(foot.goal);
            Quaternion animatedRotation = animator.GetIKRotation(foot.goal);
            float lift = Mathf.Max(0f, animatedPosition.y - soleHeight - transform.position.y);
            float liftWeight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.035f, 0.09f, lift));
            if (foot.planted && (foot.plantCollider == null || !foot.plantCollider.enabled ||
                Vector3.ProjectOnPlane(animatedPosition - foot.plantPoint, Vector3.up).sqrMagnitude >
                    plantDriftDistance * plantDriftDistance ||
                Vector3.Angle(foot.plantForward, transform.forward) > 25f || liftWeight <= 0.01f))
            {
                foot.planted = false;
                foot.plantReleased = true;
            }
            RaycastHit hit;
            bool found = Physics.Raycast(animatedPosition + Vector3.up * rayStartHeight, Vector3.down, out hit,
                rayStartHeight + maxFootCorrection + soleHeight, groundLayers, QueryTriggerInteraction.Ignore) &&
                Vector3.Dot(hit.normal, Vector3.up) >= 0.5f;
            if (!found)
            {
                Release(foot);
                foot.plantReleased = true;
                return;
            }

            Vector3 normal = hit.normal;
            RaycastHit toe;
            if (toeProbeDistance > 0f && Physics.Raycast(animatedPosition + transform.forward * toeProbeDistance +
                Vector3.up * rayStartHeight, Vector3.down, out toe,
                rayStartHeight + maxFootCorrection + soleHeight, groundLayers, QueryTriggerInteraction.Ignore) &&
                Mathf.Abs(toe.point.y - hit.point.y) <= toeProbeDistance * 0.7f &&
                Vector3.Dot(toe.normal, normal) >= 0.95f)
                normal = (normal + toe.normal).normalized;

            // Never average different stair treads into a fictitious steep support plane.
            if (!foot.planted && !foot.plantReleased && contact >= 0.8f && lift <= 0.035f)
            {
                foot.planted = true;
                foot.plantPoint = hit.point;
                foot.plantForward = transform.forward;
                foot.plantCollider = hit.collider;
            }
            normal = Vector3.RotateTowards(Vector3.up, normal, maximumFootTilt * Mathf.Deg2Rad, 0f);
            float smoothing = 1f - Mathf.Exp(-blendSpeed * Time.deltaTime);
            foot.normal = foot.hasTarget ? Vector3.Slerp(foot.normal, normal, smoothing) : normal;
            foot.rotation = Quaternion.FromToRotation(animatedRotation * Vector3.up, foot.normal) * animatedRotation;
            Vector3 soleOffset = foot.rotation * Vector3.up * soleHeight;
            Vector3 target = hit.point + soleOffset + Vector3.up * soleClearance;
            float correction = target.y - animatedPosition.y;
            if (Mathf.Abs(correction) > maxFootCorrection)
            {
                Release(foot);
                foot.plantReleased = true;
                return;
            }
            // A high contact curve can outlast the authored flat-ground stance. Do not snap
            // the ankle up an entire riser when its probe crosses the next tread.
            if (foot.hasTarget)
                target.y = target.y > foot.position.y
                    ? Mathf.MoveTowards(foot.position.y, target.y, maximumFootLiftSpeed * Time.deltaTime)
                    : Mathf.Lerp(foot.position.y, target.y, smoothing);
            target.y = Mathf.Clamp(target.y, animatedPosition.y - maxFootCorrection,
                animatedPosition.y + maxFootCorrection);
            if (foot.planted)
            {
                Vector3 drift = Vector3.ProjectOnPlane(foot.plantPoint + soleOffset - target, Vector3.up);
                float hold = 1f - Mathf.SmoothStep(0f, 1f,
                    Mathf.InverseLerp(plantDriftDistance * 0.85f, plantDriftDistance, drift.magnitude));
                hold *= 1f - Mathf.SmoothStep(0f, 1f,
                    Mathf.InverseLerp(10f, 25f, Vector3.Angle(foot.plantForward, transform.forward)));
                target += Vector3.ClampMagnitude(drift, maxPlanarCorrection) * hold;
            }
            foot.position = target;
            foot.heightCorrection = target.y - animatedPosition.y;
            foot.hasTarget = true;
            // The authored contact curve already eases foot strike and toe-off. A second
            // attack ramp would delay support until after the foot has entered the tread.
            foot.weight = contact * strength * liftWeight;
        }

        private void SolveContact(Foot foot, float contact, float soleHeight)
        {
            Vector3 animatedPosition = animator.GetIKPosition(foot.goal);
            Quaternion animatedRotation = animator.GetIKRotation(foot.goal);
            Vector3 probe = animatedPosition;

            RaycastHit hit;
            bool found = Physics.Raycast(probe + Vector3.up * rayStartHeight, Vector3.down, out hit,
                rayStartHeight + maxFootCorrection + soleHeight, groundLayers, QueryTriggerInteraction.Ignore);
            if (found && Vector3.Dot(hit.normal, Vector3.up) >= 0.5f)
            {
                // Preserve animated heel/toe motion on flat ground. Only terrain height difference
                // changes the ankle; no world-space anchor that can pop when its drift limit is reached.
                foot.heightCorrection = hit.point.y - referenceGroundHeight;
                found = Mathf.Abs(foot.heightCorrection) <= maxFootCorrection;
            }
            else found = false;

            if (!found)
            {
                foot.heightCorrection = 0f;
            }
            float smoothing = 1f - Mathf.Exp(-blendSpeed * Time.deltaTime);
            foot.terrainOffset = Mathf.Lerp(foot.terrainOffset, foot.heightCorrection, smoothing);
            foot.normal = Vector3.Slerp(foot.normal, found ? hit.normal : Vector3.up, smoothing);
            foot.position = animatedPosition + Vector3.up * foot.terrainOffset;
            foot.rotation = Quaternion.FromToRotation(Vector3.up, foot.normal) * animatedRotation;
            float terrainInfluence = Mathf.SmoothStep(0f, 1f, Mathf.Max(
                Mathf.Abs(foot.terrainOffset) / 0.025f, Vector3.Angle(Vector3.up, foot.normal) / 5f));
            float target = found ? contact * strength * terrainInfluence : 0f;
            // The authored curve already eases toe-off. Additional release lag would hold a swinging foot down.
            foot.weight = target < foot.weight ? target :
                Mathf.MoveTowards(foot.weight, target, blendSpeed * Time.deltaTime);
        }

        private void Apply(Foot foot)
        {
            animator.SetIKPositionWeight(foot.goal, foot.weight);
            float rollSupport = solverMode == FootIKMode.GroundedSole
                ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.85f, foot.weight)) : 1f;
            animator.SetIKRotationWeight(foot.goal, foot.weight * rollSupport);
            animator.SetIKPosition(foot.goal, foot.position);
            animator.SetIKRotation(foot.goal, foot.rotation);
        }

        private void Release(Foot foot)
        {
            foot.weight = 0f;
            foot.terrainOffset = 0f;
            foot.normal = Vector3.up;
            foot.heightCorrection = 0f;
            foot.hasTarget = false;
            foot.planted = false;
            foot.plantCollider = null;
            foot.plantReleased = false;
            animator.SetIKPositionWeight(foot.goal, 0f);
            animator.SetIKRotationWeight(foot.goal, 0f);
        }
    }
}
