using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ControllerFusion
{
    /// <summary>Owns an independent copy of the player's input actions and their runtime state.</summary>
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public sealed class FusionInput : MonoBehaviour
    {
        [SerializeField] private InputActionAsset actionsAsset;
        [Tooltip("Optional component implementing IFusionInputSource. Overrides local player actions.")]
        [SerializeField] private MonoBehaviour initialSource;
        [System.NonSerialized] private InputActionAsset runtimeActions;
        [System.NonSerialized] private InputActionMap playerMap;

        [field: SerializeField] public FusionControl Control { get; private set; } = new FusionControl();
        public PlayerActionSet PlayerActions { get; private set; }
        private IFusionInputSource source;
        private float dashReadyAt;
        private FusionInputFrame frame;
        internal bool LandingLocked { get; set; }
        internal bool IsReady => playerMap != null || source != null;
        internal Vector2 Movement => CanMove ? frame.Movement : Vector2.zero;
        internal bool SprintHeld => Local && CanMove && playerMap != null && PlayerActions.Sprint.IsPressed();
        internal bool JumpPressed => frame.JumpPressed;
        internal bool TraversePressed => frame.TraversePressed;
        internal bool TraverseHeld => frame.TraverseHeld;
        internal bool GrappleHeld => frame.GrappleHeld;
        internal bool GrapplePressed { get; private set; }
        internal bool HasGrapple => source != null || PlayerActions?.Grapple != null;

        internal event Action MovementStarted, MovementPerformed, MovementCanceled;
        internal event Action WalkToggleStarted, LookStarted, DashStarted, JumpStarted, SprintPerformed;

        /// <summary>Pass null to return to the configured Input Actions. The caller owns the source.</summary>
        public void SetSource(IFusionInputSource value)
        {
            if (ReferenceEquals(source, value)) return;
            source = value;
            SourceChanged?.Invoke();
            SetMovement(Vector2.zero);
            frame = default;
            GrapplePressed = false;
        }

        internal event Action SourceChanged;

        internal void StartDashCooldown(float seconds) => dashReadyAt = Time.time + seconds;

        private bool CanMove => !LandingLocked && Control.Allows(FusionAbility.Movement);
        private bool Local => source == null && isActiveAndEnabled;

        private void SetMovement(Vector2 value)
        {
            if (value == frame.Movement) return;
            bool starting = frame.Movement == Vector2.zero;
            frame.Movement = value;
            if (value == Vector2.zero)
                MovementCanceled?.Invoke();
            else
            {
                if (starting) MovementStarted?.Invoke();
                MovementPerformed?.Invoke();
            }
        }

        private void Dash()
        {
            if (Time.time >= dashReadyAt && Control.Allows(FusionAbility.Dash)) DashStarted?.Invoke();
        }

        internal void Sample()
        {
            var next = default(FusionInputFrame);
            if (isActiveAndEnabled && source != null)
            {
                // A disabled/destroyed provider must not silently hand control to the keyboard.
                if (!(source is MonoBehaviour provider) || (provider != null && provider.isActiveAndEnabled))
                {
                    var sampled = source;
                    next = sampled.ReadInput();
                    if (!ReferenceEquals(sampled, source)) return;
                }
            }
            else if (Local && PlayerActions != null)
            {
                next.Movement = PlayerActions.Movement.ReadValue<Vector2>();
                next.JumpPressed = PlayerActions.Jump.WasPressedThisFrame();
                next.TraversePressed = PlayerActions.Traverse.WasPressedThisFrame();
                next.TraverseHeld = PlayerActions.Traverse.IsPressed();
                // Custom action maps created before Grapple remain valid.
                next.GrappleHeld = PlayerActions.Grapple?.IsPressed() == true;
            }

            SetMovement(CanMove ? Vector2.ClampMagnitude(next.Movement, 1f) : Vector2.zero);
            GrapplePressed = next.GrappleHeld && !frame.GrappleHeld;
            frame.GrappleHeld = next.GrappleHeld;
            frame.JumpPressed = next.JumpPressed;
            frame.TraversePressed = next.TraversePressed;
            frame.TraverseHeld = next.TraverseHeld;
            if (source == null) return;
            if (next.LookStarted && CanMove) LookStarted?.Invoke();
            if (next.WalkTogglePressed && CanMove) WalkToggleStarted?.Invoke();
            if (next.DashPressed) Dash();
            if (next.SprintPerformed && CanMove) SprintPerformed?.Invoke();
            if (next.JumpPressed && Control.Allows(FusionAbility.Jump)) JumpStarted?.Invoke();
        }

        private void Awake()
        {
            if (initialSource != null && source == null)
            {
                source = initialSource as IFusionInputSource;
                if (source == null)
                    Debug.LogError("Initial source must implement IFusionInputSource.", this);
            }
            Initialize();
        }

        private void Initialize()
        {
            if (actionsAsset == null || runtimeActions != null)
                return;

            runtimeActions = Instantiate(actionsAsset);
            var map = runtimeActions.FindActionMap("Player");
            if (map != null && PlayerActionSet.TryCreate(map, out var actions))
            {
                playerMap = map;
                PlayerActions = actions;
                // Keep the Input System's event order, including events before FixedUpdate.
                actions.Movement.performed += ctx =>
                {
                    if (Local && CanMove) SetMovement(ctx.ReadValue<Vector2>());
                };
                actions.Movement.canceled += _ => { if (Local) SetMovement(Vector2.zero); };
                actions.WalkToggle.started += _ => { if (Local && CanMove) WalkToggleStarted?.Invoke(); };
                actions.Look.started += _ => { if (Local && CanMove) LookStarted?.Invoke(); };
                actions.Dash.started += _ => { if (Local) Dash(); };
                actions.Jump.started += _ => { if (Local && Control.Allows(FusionAbility.Jump)) JumpStarted?.Invoke(); };
                actions.Sprint.performed += _ => { if (Local && CanMove) SprintPerformed?.Invoke(); };
            }
        }

        private void OnEnable()
        {
            Initialize();
            playerMap?.Enable();
        }

        private void OnDisable()
        {
            SetMovement(Vector2.zero);
            frame = default;
            GrapplePressed = false;
            playerMap?.Disable();
        }

        private void OnDestroy()
        {
            if (runtimeActions != null)
                Destroy(runtimeActions);
        }

        public sealed class PlayerActionSet
        {
            public InputAction Movement { get; }
            public InputAction WalkToggle { get; }
            public InputAction Look { get; }
            public InputAction Dash { get; }
            public InputAction Sprint { get; }
            public InputAction Jump { get; }
            public InputAction Traverse { get; }
            public InputAction Grapple { get; }

            private PlayerActionSet(InputActionMap map)
            {
                Movement = map.FindAction("Movement");
                WalkToggle = map.FindAction("Walk Toggle");
                Look = map.FindAction("Look");
                Dash = map.FindAction("Dash");
                Sprint = map.FindAction("Sprint");
                Jump = map.FindAction("Jump");
                Traverse = map.FindAction("Traverse");
                Grapple = map.FindAction("Grapple");
            }

            internal static bool TryCreate(InputActionMap map, out PlayerActionSet actions)
            {
                actions = new PlayerActionSet(map);
                return actions.Movement != null && actions.WalkToggle != null && actions.Look != null &&
                    actions.Dash != null && actions.Sprint != null && actions.Jump != null && actions.Traverse != null;
            }
        }
    }
}
