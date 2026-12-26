using UnityEngine;

namespace ControllerFusion
{
    /// <summary>Read once per player Update. Pressed/performed fields are one-frame pulses.</summary>
    public interface IFusionInputSource
    {
        FusionInputFrame ReadInput();
    }

    public struct FusionInputFrame
    {
        /// <summary>View-relative movement, with forward on the Y axis.</summary>
        public Vector2 Movement;
        public bool JumpPressed, DashPressed, WalkTogglePressed, SprintPerformed;
        public bool GrappleHeld;
        public bool TraversePressed, TraverseHeld, LookStarted;
    }
}
