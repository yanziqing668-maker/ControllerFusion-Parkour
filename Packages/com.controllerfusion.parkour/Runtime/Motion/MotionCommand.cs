using UnityEngine;

namespace ControllerFusion
{
    internal enum MotionCommandKind
    {
        None,
        SetVelocity,
        ChangeVelocity,
        Accelerate,
        RotateTo,
        MovePose
    }

    /// <summary>A single physics request. The default value performs no operation.</summary>
    public readonly struct MotionCommand
    {
        internal MotionCommandKind Kind { get; }
        internal Vector3 Vector { get; }
        internal Quaternion Rotation { get; }

        private MotionCommand(MotionCommandKind kind, Vector3 vector, Quaternion rotation)
        {
            Kind = kind;
            Vector = vector;
            Rotation = rotation;
        }

        public static MotionCommand SetVelocity(Vector3 velocity)
        {
            return new MotionCommand(MotionCommandKind.SetVelocity, velocity, default);
        }

        public static MotionCommand ChangeVelocity(Vector3 velocityChange)
        {
            return new MotionCommand(MotionCommandKind.ChangeVelocity, velocityChange, default);
        }

        public static MotionCommand Accelerate(Vector3 acceleration)
        {
            return new MotionCommand(MotionCommandKind.Accelerate, acceleration, default);
        }

        public static MotionCommand RotateTo(Quaternion rotation)
        {
            return new MotionCommand(MotionCommandKind.RotateTo, default, rotation);
        }

        public static MotionCommand MovePose(Vector3 position, Quaternion rotation)
        {
            return new MotionCommand(MotionCommandKind.MovePose, position, rotation);
        }
    }
}
