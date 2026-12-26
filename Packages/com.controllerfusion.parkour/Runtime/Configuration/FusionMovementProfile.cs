using UnityEngine;

namespace ControllerFusion
{
    [CreateAssetMenu(fileName = "FusionMovement", menuName = "Controller Fusion/Movement Profile")]
    public sealed class FusionMovementProfile : ScriptableObject
    {
        [SerializeField] private HorizontalSwingSettings horizontalSwing = new HorizontalSwingSettings();
        [SerializeField] private VerticalSwingSettings verticalSwing = new VerticalSwingSettings();
        [SerializeField] private GrappleSettings grapple = new GrappleSettings();
        private static readonly GrappleSettings DefaultGrapple = new GrappleSettings();
        internal GrappleSettings Grapple => grapple ?? DefaultGrapple;
        private static readonly HorizontalSwingSettings DefaultHorizontal = new HorizontalSwingSettings();

        private HorizontalSwingSettings Horizontal => horizontalSwing ?? DefaultHorizontal;
        internal CrossbarReach CatchReach(bool fromWall) => fromWall ? Horizontal.wallCatch : Horizontal.runningCatch;
        internal SwingTuning CaptureSwing() => new SwingTuning(Horizontal);
        internal PoleTuning CapturePole() => new PoleTuning(verticalSwing);

        [field: SerializeField] public  PlayerGroundedData GroundedData { get; private set; }
        [field: SerializeField] public  PlayerAirborneData AirborneData { get; private set; }
    }
}
