using UnityEngine;
using UnityEngine.InputSystem;

namespace ControllerFusion.Samples
{
    /// <summary>Scene entry point for player input and diagnostic UI.</summary>
    [DefaultExecutionOrder(20)]
    public sealed class FusionLabOverlay : MonoBehaviour
    {
        [SerializeField] private ControllerFusionPlayer player;
        [SerializeField] private bool showPanel = true;
        private FusionLocomotionPresentation presentation;
        private HumanoidFootIK footIK;
        private ParkourSession session;
        private WallClipPreview wallPreview => session?.Playback;
        internal string AirLabel => wallPreview?.MotionLabel;
        private PreviewCourse course => session?.Course;
#if UNITY_EDITOR
        internal PreviewCourse ActiveCourse => course;
        internal string AirSelection => wallPreview?.Selection;
        internal float? PoseWeight => wallPreview?.LayerWeight;
#endif

        private void Start()
        {
            presentation = player.GetComponent<FusionLocomotionPresentation>();
            footIK = player.GetComponent<HumanoidFootIK>();
            if (gameObject.scene.name == "ControllerFusion_Parkour")
                session = ParkourSession.Create(player);
        }

        private void LateUpdate()
        {
            session?.AlignPose();
            useGUILayout = course?.InCircuit != true;
        }
        private void OnDestroy() => session?.Dispose();

        private void Update()
        {
            var keys = Keyboard.current;
            session?.Tick(PracticeShortcuts.ReadStyle(keys));
            if (keys == null) return;
            if (session != null) PracticeShortcuts.Dispatch(keys, player, session);
            if (keys.f1Key.wasPressedThisFrame)
            {
                if (course?.InCircuit == true) showCircuit = !showCircuit;
                else if (course?.InGrapplePractice == true) showGrappleDebug = !showGrappleDebug;
                else showPanel = !showPanel;
            }
            if (keys.f2Key.wasPressedThisFrame) footIK.IKEnabled = !footIK.IKEnabled;
            if (keys.f3Key.wasPressedThisFrame)
                footIK.SolverMode = footIK.SolverMode == FootIKMode.GroundedSole
                    ? FootIKMode.TerrainRelative : FootIKMode.GroundedSole;
        }

        private bool showCircuit = true, showGrappleDebug;
        private readonly CircuitHud circuitHud = new CircuitHud();

        internal string CircuitStatus => course?.CircuitLabel;
        private void OnGUI()
        {
            if (course?.InCircuit == true)
            {
                if (showCircuit && Event.current.type == EventType.Repaint)
                {
                    circuitHud.Draw(course.LiveCue, course.LiveTitle, course.CircuitPhase == SprintStatus.Failed);
                }
                return;
            }
            if (course?.RaceStatus is string status) GUI.Box(new Rect(Screen.width / 2f - 305, Screen.height - 44, 610, 30), status);
            bool diagnostics = course?.InGrapplePractice == true ? showGrappleDebug : showPanel;
            if (!Application.isPlaying || !diagnostics || presentation == null || player.Motor == null) return;
            GUILayout.BeginArea(new Rect(12f, 12f, 480f, 264f), GUI.skin.box);
            GUILayout.Label("9 Grapple (RMB)  6 Summit  7 Spire  8 Weave  I Circuit  O Pole  P Link  B Bar  U Fork  Y Run  T Bend  R Relay  M/V Chain  L Sill  K Air  J Roof  H Trial  F6 Track  F7 Back  F8-11 Labs  G Rise");
            string solver = "[F3] solver: " + footIK.SolverMode;
            if (wallPreview != null)
            {
                solver += wallPreview.Active
                    ? "  F4 P3 FLOW  F5 " + (session.DynamicLens ? "Dynamic" : "Stable") : "  F4 Original";
                if (player.GroundPreview != null)
                {
                    string detail = wallPreview.MotionLabel;
                    if (detail == "STOP" || detail == "LAND")
                        detail += $"    {wallPreview.Entry:F1} m/s    {wallPreview.Travel:F2} m";
                    GUILayout.Label("Last action    " + detail);
                    GUILayout.Label("[N] Air style " + (wallPreview.AutoStyle ? "Auto" : "Manual") + "    " + wallPreview.Selection);
                }
            }
            else if (gameObject.scene.name == "ControllerFusion_Parkour")
                GUILayout.Label("Preview unavailable - check controller / CLazy assets");
            GUILayout.Label(solver);
            GUILayout.Label("State: " + player.CurrentStateName);
            GUILayout.Label(string.Format("Speed {0:F2} m/s   tree {1:F2}   rate x{2:F2}",
                player.Motion.PlanarSpeed, presentation.TreeSpeed, presentation.GaitRate));
            GUILayout.Label(string.Format("Turn {0:F2} rad ({1:F0} deg)",
                presentation.TurnRadians, presentation.TurnRadians * Mathf.Rad2Deg));
            GUILayout.Label(string.Format("Contact L/R {0:F2} / {1:F2}   IK {2:F2} / {3:F2}",
                footIK.LeftContact, footIK.RightContact, footIK.LeftWeight, footIK.RightWeight));
            GUILayout.Label(string.Format("Pelvis {0:F3} m   support {1}", footIK.PelvisOffset, footIK.SupportAllowed));
            footIK.IKEnabled = GUILayout.Toggle(footIK.IKEnabled, "Foot IK enabled");
            GUILayout.EndArea();
        }
    }
}
