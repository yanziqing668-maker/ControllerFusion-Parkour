using UnityEngine;

namespace ControllerFusion
{
    /// <summary>Feeds B's standing tree from A's physical motion; contains no movement commands.</summary>
    [RequireComponent(typeof(ControllerFusionPlayer), typeof(Animator), typeof(HumanoidFootIK))]
    public sealed class FusionLocomotionPresentation : MonoBehaviour
    {
        public const string SpeedParameter = "PlanarSpeed";
        public const string TurnParameter = "TurnRadians";
        public const string RateParameter = "GaitRate";

        [SerializeField] private float parameterDamping = 0.08f;
        [SerializeField] private float runReferenceSpeed = 5f;
        [SerializeField] private float maximumTurnRadians = 2.47f;

        public float TreeSpeed { get; private set; }
        public float TurnRadians { get; private set; }
        public float GaitRate { get; private set; } = 1f;

        private static readonly int SpeedHash = Animator.StringToHash(SpeedParameter);
        private static readonly int TurnHash = Animator.StringToHash(TurnParameter);
        private static readonly int RateHash = Animator.StringToHash(RateParameter);
        private static readonly int WallActionHash = Animator.StringToHash("WallAction");
        private bool hasWallAction;
        private ControllerFusionPlayer player;
        private Animator animator;
        private HumanoidFootIK footIK;

        private void Awake()
        {
            player = GetComponent<ControllerFusionPlayer>();
            animator = GetComponent<Animator>();
            footIK = GetComponent<HumanoidFootIK>();
            foreach (var parameter in animator.parameters)
            {
                if (parameter.nameHash == WallActionHash && parameter.type == AnimatorControllerParameterType.Int)
                {
                    hasWallAction = true;
                    break;
                }
            }
        }

        private void Update()
        {
            if (player.Motor == null)
                return;

            MotionSnapshot motion = player.Motion;
            // atan2 is an angular deviation in radians, never lateral input or strafe velocity.
            float turn = motion.PlanarSpeed > 0.15f
                ? Mathf.Atan2(motion.LocalVelocity.x, motion.LocalVelocity.z) : 0f;
            turn = Mathf.Clamp(turn, -maximumTurnRadians, maximumTurnRadians);
            animator.SetFloat(SpeedHash, motion.PlanarSpeed, parameterDamping, Time.deltaTime);
            animator.SetFloat(TurnHash, turn, parameterDamping, Time.deltaTime);
            GaitRate = Mathf.Clamp(motion.PlanarSpeed / runReferenceSpeed, 1f, 1.85f);
            if (player.GroundPreview is { } preview)
                GaitRate = preview.GaitRate(motion.PlanarSpeed, GaitRate);
            animator.SetFloat(RateHash, GaitRate);
            TreeSpeed = animator.GetFloat(SpeedHash);
            TurnRadians = animator.GetFloat(TurnHash);
            if (hasWallAction)
                animator.SetInteger(WallActionHash, player.WallAnimation);
            footIK.SupportAllowed = player.SupportsFootIK;
        }
    }
}
