using UnityEngine;

namespace ControllerFusion
{
    // Static, horizontal trigger. Local X spans the grip.
    [RequireComponent(typeof(BoxCollider))]
    public sealed class SwingBar : MonoBehaviour
    {
        public bool Vertical;
        public bool PreferLeft;
        public bool FreeSwing;
        public bool PreserveTransfer { get; set; }
        public bool WallCatch { get; set; }
        internal const float CatchLead = .72f;
        internal const float CatchHeight = 1.61f;
        public SwingBar ForwardLink;
        public Vector3? FlightTarget { get; set; }
        private void Reset() => GetComponent<BoxCollider>().isTrigger = true;
    }
}
