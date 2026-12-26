using UnityEngine;

namespace ControllerFusion
{
    public readonly struct LowClimbTarget
    {
        public Collider Wall { get; }
        public Collider Support { get; }
        public Vector3 WallNormal { get; }
        public Vector3 Edge { get; }
        public Vector3 HandAnchor { get; }
        public Vector3 FootAnchor { get; }
        public Vector3 Standing { get; }
        public Quaternion Facing { get; }
        public bool IsHigh { get; }
        public bool IsVault { get; }

        internal LowClimbTarget(Collider wall, Collider support, Vector3 normal, Vector3 edge,
            Vector3 handAnchor, Vector3 footAnchor, Vector3 standing, Quaternion facing, bool high, bool vault = false)
        {
            Wall = wall;
            Support = support;
            WallNormal = normal;
            Edge = edge;
            HandAnchor = handAnchor;
            FootAnchor = footAnchor;
            Standing = standing;
            Facing = facing;
            IsHigh = high;
            IsVault = vault;
        }
    }
}
