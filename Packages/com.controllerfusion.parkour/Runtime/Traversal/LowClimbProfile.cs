using UnityEngine;

namespace ControllerFusion
{
    [CreateAssetMenu(menuName = "Controller Fusion/Low Climb Profile")]
    public sealed class LowClimbProfile : ScriptableObject
    {
        [Header("Detection")]
        [SerializeField] private LayerMask obstacleLayers = ~0;
        [SerializeField] private LayerMask supportLayers = 1 << 6;
        [SerializeField, Min(0.1f)] private float reach = 0.85f;
        [SerializeField, Min(0.1f)] private float minimumHeight = 0.55f;
        [SerializeField, Min(0.1f)] private float maximumLowHeight = 1.1f;
        [SerializeField, Min(0.1f)] private float maximumHeight = 2.2f;
        [SerializeField, Range(0f, 60f)] private float approachAngle = 35f;
        [SerializeField, Range(0f, 30f)] private float topSlope = 10f;
        [SerializeField, Min(0.01f)] private float clearance = 0.06f;
        [SerializeField, Min(0.001f)] private float collisionSkin = 0.015f;
        [SerializeField, Min(0f)] private float landingInset = 0.22f;
        [SerializeField, Min(0.01f)] private float supportReach = 0.5f;
        [SerializeField, Min(0f)] private float landingSupportReach = 0.18f;
        [SerializeField, Min(0.001f)] private float surfaceHeightTolerance = 0.08f;

        [Header("Vault")]
        [SerializeField] private float vaultMaximumHeight = 1.05f;
        [SerializeField] private float vaultMaximumThickness = 0.75f;
        [SerializeField] private float vaultLandingInset = 0.75f;
        internal float VaultMaximumHeight => vaultMaximumHeight;
        internal float VaultMaximumThickness => vaultMaximumThickness;
        internal float VaultLandingInset => vaultLandingInset;

        [Header("Exit (normalized time)")]
        [SerializeField] private float lowExitTime = 0.9f;
        [SerializeField] private float highExitTime = 0.8333333f;

        [Header("Left hand contact")]
        [SerializeField] private Vector3 handOffset = new Vector3(-0.22f, 0.025f, 0.035f);
        [SerializeField, Range(0.01f, 0.2f)] private float fullHandPositionEnd = 0.1f;
        [SerializeField, Range(0.11f, 0.5f)] private float handHeightEnd = 0.3f;

        [Header("High climb contacts")]
        [SerializeField] private Vector3 highFootOffset = Vector3.down * 0.95f;
        [SerializeField] private Vector3 highHandOffset = Vector3.right * 0.3f;
        [SerializeField] private Vector2 highFootWindow = new Vector2(0f, 0.13f);
        [SerializeField] private Vector2 highHandWindow = new Vector2(0.2f, 0.32f);

        internal int ObstacleLayers => obstacleLayers;
        internal int SupportLayers => supportLayers;
        internal float Reach => reach;
        internal float MinimumHeight => minimumHeight;
        internal float MaximumLowHeight => maximumLowHeight;
        internal float MaximumHeight => maximumHeight;
        internal float ApproachAngle => approachAngle;
        internal float TopSlope => topSlope;
        internal float Clearance => clearance;
        internal float CollisionSkin => collisionSkin;
        internal float LandingInset => landingInset;
        internal float SupportReach => supportReach;
        internal float LandingSupportReach => landingSupportReach;
        internal float SurfaceHeightTolerance => surfaceHeightTolerance;
        internal Vector3 HandOffset => handOffset;
        internal Vector3 HighFootOffset => highFootOffset;
        internal Vector3 HighHandOffset => highHandOffset;
        public float FullHandPositionEnd => fullHandPositionEnd;
        public float HandHeightEnd => handHeightEnd;
        public Vector2 HighFootWindow => highFootWindow;
        public Vector2 HighHandWindow => highHandWindow;
        public float LowExitTime => lowExitTime;
        public float HighExitTime => highExitTime;
        public float LowTimeout => 1.4f;
        public float HighTimeout => 1.85f;
    }
}
