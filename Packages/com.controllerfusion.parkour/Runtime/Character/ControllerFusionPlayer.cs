using ControllerFusion.AirCore;
using System.Collections.Generic;
using UnityEngine;

namespace ControllerFusion
{
    public interface IGroundMotionPreview
    {
        Vector3 VelocityChange(PlayerMovementState state, Vector3 current, Vector3 target, out float? yaw);
        MomentumPolicy Momentum { get; }
        float Brake(float elapsed);
        float GaitRate(float speed, float original);
    }

    /// <summary>Assembles a character's input, movement, traversal and animation state.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider), typeof(FusionInput))]
    public sealed class ControllerFusionPlayer : MonoBehaviour
    {
        // Optional sample tuning. Null keeps the authored movement profile intact.
        public IGroundMotionPreview GroundPreview { get; set; }
        private bool previewFlight, allowAirCatch;
        private bool pendingFloor;
        public bool PendingFloor => pendingFloor;
        public bool IsStyleFlight => InPreviewFlight;
        private float supportedFor;
        private readonly AirContact airContact = new AirContact();
        private long flight;
        private readonly MotionFeed feed = new MotionFeed();
        public Vector3 VaultAnchor => movementStateMachine?.ActiveClimb?.Anchor ?? default;
        public float VaultLiftMeters => movementStateMachine?.ActiveClimb?.Lift ?? 0;
        public float VaultTime => movementStateMachine?.ActiveClimb?.Progress ?? 0;
        public FrameCore.Pair MotionFrames => feed.Snapshot;
        public ContactReason LastSupportReason { get; private set; }

        public void BeginPreviewFlight(bool allowCatch)
        {
            allowAirCatch = allowCatch;
            airContact.BeginFlight(++flight);
            previewFlight = GroundPreview != null && movementStateMachine.IsAirborne;
            pendingFloor = false;
            supportedFor = 0;
        }

        private bool InPreviewFlight => previewFlight && GroundPreview != null &&
            movementStateMachine.IsAirborne && movementStateMachine.WallAnimation == 0;

        // Ground-layer triggers also touch vertical faces and narrow sills. Keep
        // physical collisions, but require support under the feet before landing.
        private void CheckPreviewFloor()
        {
            if (!InPreviewFlight)
            {
                previewFlight = false;
                pendingFloor = false;
                return;
            }
            var motion = Motion;
            // The floating capsule bottom is above the visual root. On a fast
            // descent the root can already be below the floor at trigger entry.
            // Cast from inside the capsule to the intended standing plane.
            var bounds = ColliderUtility.CapsuleColliderData.Collider.bounds;
            var origin = bounds.center;
            float reach = origin.y - motion.Position.y + .02f;
            // Recover a supported body even if the trigger edge was lost.
            if (!pendingFloor && (motion.VerticalSpeed < -.05f ||
                movementStateMachine.CurrentState is not PlayerFallingState)) return;
            bool Floor(Vector3 from, out RaycastHit hit) =>
                Physics.Raycast(from, Vector3.down, out hit, reach, LayerData.GroundLayer,
                    QueryTriggerInteraction.Ignore) && hit.normal.y >= .6f;
            if (motion.VerticalSpeed > .05f || !Floor(origin, out var support) ||
                (!pendingFloor && support.point.y < bounds.min.y - .025f))
            {
                supportedFor = 0;
                return;
            }
            // A real platform continues into the next step. A stationary player
            // can also settle on narrow support without another trigger enter.
            supportedFor += Time.fixedDeltaTime;
            var step = Vector3.ProjectOnPlane(motion.Velocity, Vector3.up) * .085f;
            bool ahead = Floor(origin + step, out var forward);
            FloorProbe Probe(RaycastHit hit) => new FloorProbe(hit.normal.y, hit.point.y,
                hit.collider.GetInstanceID(), hit.rigidbody ? hit.rigidbody.GetPointVelocity(hit.point).y : 0);
            var result = airContact.Tick(Time.fixedDeltaTime, true, motion.VerticalSpeed, Probe(support),
                ahead ? Probe(forward) : FloorProbe.Miss, step.magnitude / .085f);
            LastSupportReason = result.Reason;
            // A narrow platform may leave no forward ray. Recover only after the
            // capsule really rests on it, never from a passing trigger alone.
            if (result.Action != ContactAction.Landed && (supportedFor < .10f ||
                Mathf.Abs(motion.VerticalSpeed) > .05f || support.point.y < bounds.min.y - .025f)) return;
            previewFlight = false;
            pendingFloor = false;
            movementStateMachine.OnTriggerEnter(support.collider);
        }
        [field: SerializeField] public FusionMovementProfile Data { get; private set; }
        [field: SerializeField] public PlayerCapsuleColliderUtility ColliderUtility { get; private set; } = new PlayerCapsuleColliderUtility();
        [field: SerializeField] public PlayerLayerData LayerData { get; private set; } = new PlayerLayerData();
        [field: SerializeField] public PlayerAnimationData AnimationData { get; private set; } = new PlayerAnimationData();
        [field: SerializeField] public LowClimbProfile LowClimb { get; private set; }

        [SerializeField] private Transform movementView;
        [SerializeField] private FusionCameraRig cameraRig;

        public FusionInput Input { get; private set; }
        public FusionControl Control => Input.Control;
        public Transform MainCameraTransform { get; private set; }
        public FusionCameraRig CameraRig => cameraRig;
        internal float ViewYaw => MainCameraTransform != null ? MainCameraTransform.eulerAngles.y : 0f;
        internal Vector3 ViewMovement => Quaternion.Euler(0f, ViewYaw, 0f) *
            new Vector3(Input.Movement.x, 0, Input.Movement.y);
        internal float ViewPitch => MainCameraTransform != null ? MainCameraTransform.eulerAngles.x : 0f;
        public RigidbodyMotor Motor { get; private set; }
        public AnimationHandler Animation { get; private set; }
        public MotionSnapshot Motion => Motor.CaptureSnapshot();
        public bool TryPreviewSlide() => GroundPreview != null && movementStateMachine != null && movementStateMachine.StartSlide();
        private readonly MomentumPolicy defaults = new MomentumPolicy();
        public MomentumPolicy Momentum
        {
            get
            {
                if (GroundPreview?.Momentum != null) return GroundPreview.Momentum;
                return defaults;
            }
        }
        public TraversalFlow Flow => movementStateMachine?.Flow ?? default;
        public MotionPose CurrentPose => movementStateMachine?.CurrentPose ?? MotionPose.Other;
        public string CurrentStateName => movementStateMachine?.CurrentStateName ?? string.Empty;
        public bool SupportsFootIK => movementStateMachine != null && movementStateMachine.SupportsFootIK;
        public LowClimbFailure LastLowClimbFailure =>
            movementStateMachine?.ActiveClimb?.LastFailure ?? movementStateMachine?.LastClimbFailure ?? LowClimbFailure.None;

        private PlayerMovementStateMachine movementStateMachine;
        private bool started;
        private float traverseRequestUntil = float.NegativeInfinity;

        public Vector3? GrappleAnchor => movementStateMachine?.Grapple.Anchor;
        public Vector3? GrappleTarget => movementStateMachine?.Grapple.Target;

        public bool TryResetPracticePose(Vector3 position, Quaternion rotation)
        {
            if (!Motor.TryResetPreviewPose(position, rotation)) return false;
            movementStateMachine.Grapple.ResetPractice();
            return true;
        }

        public bool PoleAiming => movementStateMachine?.Pole?.Aiming == true;
        public Vector3? PoleHeading => movementStateMachine?.Pole?.Heading;
        public Vector3 PoleLeft => movementStateMachine.Pole.LeftGrip;
        public Vector3 PoleRight => movementStateMachine.Pole.RightGrip;
        public float CrossingSeconds => movementStateMachine?.JumpingState.CrossingSeconds ?? 0;
        public float BarFlightSeconds => movementStateMachine?.JumpingState.BarFlightSeconds ?? 0;
        public Vector3? SwingDestination => movementStateMachine?.SwingDestination;
        public GripTimeline.Snapshot GripFrame => movementStateMachine?.GripFrame ?? default;
        public GripTimeline.Pose GripPose => movementStateMachine?.GripPose ?? default;
        public float GripAge => movementStateMachine?.GripAge ?? 0;
        public float GripDrive => (float)GripPose.Extension;
        public float PolePhase => movementStateMachine?.PolePhase ?? 0;
        public bool ShortSwingLink => movementStateMachine?.ShortSwingLink == true;
        public float? SwingPhase => movementStateMachine?.SwingPhase;
        public Vector3? BarGrip => movementStateMachine?.Grip;
        public PlayerHangingState ActiveHang => movementStateMachine?.ActiveHang;
        internal int WallAnimation => movementStateMachine?.WallAnimation ?? 0;

        public bool TryGetLowClimb(out LowClimbTarget target)
        {
            var climb = movementStateMachine?.ActiveClimb;
            if (climb != null)
                return climb.TryGetPresentation(out target);

            target = default;
            return false;
        }

        public void QueueLowClimbRootMotion(Vector3 deltaPosition, Quaternion deltaRotation, float progress)
        {
            movementStateMachine?.ActiveClimb?.QueueRootMotion(deltaPosition, deltaRotation, progress);
        }

        private void Awake() => Initialize();

        private void Initialize()
        {
            Input = GetComponent<FusionInput>();
            var animator = GetComponentInChildren<Animator>();
            if (Data == null || Input == null || !Input.IsReady || animator == null || animator.runtimeAnimatorController == null ||
                ColliderUtility?.TriggerColliderData?.GroundCheckCollider == null)
            {
                Debug.LogError("ControllerFusion requires a movement profile, Player actions or an external input source, " +
                    "a ground trigger and an Animator Controller.", this);
                enabled = false;
                return;
            }

            Motor = new RigidbodyMotor(GetComponent<Rigidbody>());
            ColliderUtility.Initialize(gameObject);
            ColliderUtility.ApplyDimensions();
            var fallbackCamera = Camera.main;
            MainCameraTransform = movementView != null ? movementView : fallbackCamera != null ? fallbackCamera.transform : null;

            AnimationData.Initialize();
            animator.applyRootMotion = false;
            Animation = new AnimationHandler(animator, CreateAnimationBindings());
            movementStateMachine = new PlayerMovementStateMachine(this);
        }

        private void OnValidate()
        {
            // Unity calls this while a newly added component is still being configured.
            if (ColliderUtility?.DefaultColliderData == null || ColliderUtility.SlopeData == null ||
                ColliderUtility.TriggerColliderData?.GroundCheckCollider == null)
            {
                return;
            }

            ColliderUtility.Initialize(gameObject);
            ColliderUtility.ApplyDimensions();
        }

        private void OnEnable()
        {
            if (movementStateMachine == null)
                Initialize();

            if (movementStateMachine == null) return;
            Input.SourceChanged += ClearInputRequests;
            Input.JumpStarted += movementStateMachine.BufferCarryJump;
            Input.WalkToggleStarted += movementStateMachine.ToggleWalk;
            if (started)
            {
                movementStateMachine.ChangeState(movementStateMachine.IdelingState);
            }
        }

        private void Start()
        {
            started = true;
            movementStateMachine.ChangeState(movementStateMachine.IdelingState);
        }

        private void OnDisable()
        {
            if (Input != null && movementStateMachine != null)
            {
                Input.SourceChanged -= ClearInputRequests;
                Input.JumpStarted -= movementStateMachine.BufferCarryJump;
                Input.WalkToggleStarted -= movementStateMachine.ToggleWalk;
            }
            ClearInputRequests();
            feed.Reset();
            previewFlight = pendingFloor = false;
            movementStateMachine?.Stop();
        }

        private void ClearInputRequests()
        {
            traverseRequestUntil = float.NegativeInfinity;
            movementStateMachine?.Grapple.Cancel();
            movementStateMachine?.ClearWallJump();
            movementStateMachine?.ClearCarryJump();
        }

        private void Update()
        {
            UpdateMovement();
            if (GroundPreview != null) feed.Publish(this, movementStateMachine.ReusableData.MovementInput, false);
        }

        private void UpdateMovement()
        {
            Input.Sample();
            if (movementStateMachine.Grapple.ReadInput())
            {
                traverseRequestUntil = float.NegativeInfinity;
                return;
            }
            movementStateMachine.HandleInput();
            if (!Control.Allows(FusionAbility.Jump)) movementStateMachine.ClearCarryJump();
            if (Input.JumpPressed && !BarGrip.HasValue)
                movementStateMachine.QueueWallJump();

            if (!Control.AnyAllowed(FusionAbility.Traversal))
                traverseRequestUntil = float.NegativeInfinity;
            else if (Input.TraversePressed)
                traverseRequestUntil = Time.time + Mathf.Clamp(Momentum.traversalWindow, 0, .4f);
            if (traverseRequestUntil > float.NegativeInfinity && (Input.TraverseHeld || Time.time <= traverseRequestUntil))
            {
                if (movementStateMachine.CanStartClimb && movementStateMachine.TryStartClimb())
                {
                    traverseRequestUntil = float.NegativeInfinity;
                    return;
                }
            }
            else
            {
                traverseRequestUntil = float.NegativeInfinity;
            }
            if (GroundPreview != null && (!InPreviewFlight || allowAirCatch) && movementStateMachine.TryFlowObstacle()) return;
            movementStateMachine.Update();
        }

        private void FixedUpdate()
        {
            CheckPreviewFloor();
            if (!movementStateMachine.TrySwing()) movementStateMachine.UpdateWallTraversal();
            movementStateMachine.AdvanceGripTail();
            movementStateMachine.PhysicsUpdate();
            if (GroundPreview != null) feed.Publish(this, movementStateMachine.ReusableData.MovementInput, true);
        }

        private void OnTriggerEnter(Collider collider)
        {
            if (InPreviewFlight && LayerData.IsGroundLayer(collider.gameObject.layer))
            {
                pendingFloor = true;
                return;
            }
            movementStateMachine?.OnTriggerEnter(collider);
        }

        private void OnTriggerExit(Collider collider)
        {
            movementStateMachine?.OnTriggerExit(collider);
        }

        public void OnMovementStateAnimationEnterEvent()
        {
            movementStateMachine?.OnAnimationEnterEvent();
        }

        public void OnMovementStateAnimationExitEvent()
        {
            movementStateMachine?.OnAnimationExitEvent();
        }

        public void OnMovementStateAnimationTransitionEvent()
        {
            movementStateMachine?.OnAnimationTransitionEvent();
        }

        private IReadOnlyDictionary<AnimationFlag, int> CreateAnimationBindings()
        {
            return new Dictionary<AnimationFlag, int>
            {
                { AnimationFlag.Grounded, AnimationData.GroundedParameterHash },
                { AnimationFlag.Moving, AnimationData.MovingParameterHash },
                { AnimationFlag.Stopping, AnimationData.StoppingParameterHash },
                { AnimationFlag.Landing, AnimationData.LandingParameterHash },
                { AnimationFlag.Airborne, AnimationData.AirborneParameterHash },
                { AnimationFlag.Idle, AnimationData.IdleParameterHash },
                { AnimationFlag.Dash, AnimationData.DashParameterHash },
                { AnimationFlag.Walk, AnimationData.WalkParameterHash },
                { AnimationFlag.Run, AnimationData.RunParameterHash },
                { AnimationFlag.Sprint, AnimationData.SprintParameterHash },
                { AnimationFlag.MediumStop, AnimationData.MediumStopParameterHash },
                { AnimationFlag.HardStop, AnimationData.HardStopParameterHash },
                { AnimationFlag.Roll, AnimationData.RollParameterHash },
                { AnimationFlag.HardLanding, AnimationData.HardFallingParameterHash },
                { AnimationFlag.Fall, AnimationData.FallParameterHash }
            };
        }
    }
}
