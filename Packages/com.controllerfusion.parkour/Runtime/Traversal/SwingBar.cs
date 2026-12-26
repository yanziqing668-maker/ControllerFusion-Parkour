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
        public float MinimumCrossbarLead => WallCatch ? .30f : .48f;

        // Shared geometry only. The state owns admission, radius and timing.
        // Approach is the normalized horizontal velocity, not the body facing.
        public static bool TryProjectCrossbar(BoxCollider box, Vector3 position, Vector3 approach,
            out Vector3 anchor, out Vector3 forward)
        {
            var t = box.transform;
            var span = t.right;
            var center = t.TransformPoint(box.center);
            float side = Vector3.Dot(position - center, span);
            anchor = center + span * side;
            forward = Vector3.Cross(span, Vector3.up).normalized;
            if (Vector3.Dot(forward, approach) < 0) forward = -forward;
            return Mathf.Abs(span.y) <= .01f &&
                Mathf.Abs(side) + .32f <= box.size.x * Mathf.Abs(t.lossyScale.x) * .5f &&
                Vector3.Dot(forward, approach) >= .88f;
        }

        private void Reset() => GetComponent<BoxCollider>().isTrigger = true;
    }
}
