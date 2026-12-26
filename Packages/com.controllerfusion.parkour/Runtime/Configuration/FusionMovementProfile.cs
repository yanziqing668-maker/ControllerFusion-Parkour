using UnityEngine;

namespace ControllerFusion
{
    [CreateAssetMenu(fileName = "FusionMovement", menuName = "Controller Fusion/Movement Profile")]
    public sealed class FusionMovementProfile : ScriptableObject
    {
        [SerializeField] private HorizontalSwingSettings horizontalSwing = new HorizontalSwingSettings();
        [SerializeField] private VerticalSwingSettings verticalSwing = new VerticalSwingSettings();
        private static readonly HorizontalSwingSettings DefaultHorizontal = new HorizontalSwingSettings();

        internal SwingTuning CaptureSwing() => new SwingTuning(horizontalSwing ?? DefaultHorizontal);
        internal PoleTuning CapturePole() => new PoleTuning(verticalSwing);

        [field: SerializeField] public  PlayerGroundedData GroundedData { get; private set; }
        [field: SerializeField] public  PlayerAirborneData AirborneData { get; private set; }
    }
}
