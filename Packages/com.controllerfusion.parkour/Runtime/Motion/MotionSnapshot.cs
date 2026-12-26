using UnityEngine;

namespace ControllerFusion
{
    /// <summary>Motion sampled from the readable Rigidbody state at the time of capture.</summary>
    public readonly struct MotionSnapshot
    {
        public Vector3 Position { get; }
        public Vector3 Velocity { get; }
        public Quaternion Rotation { get; }
        public Vector3 LocalVelocity { get; }
        public float PlanarSpeed { get; }
        public float VerticalSpeed { get; }

        public MotionSnapshot(Vector3 position, Vector3 velocity, Quaternion rotation)
        {
            Position = position;
            Velocity = velocity;
            Rotation = rotation;
            LocalVelocity = Quaternion.Inverse(rotation) * velocity;
            PlanarSpeed = new Vector2(velocity.x, velocity.z).magnitude;
            VerticalSpeed = velocity.y;
        }
    }
}
