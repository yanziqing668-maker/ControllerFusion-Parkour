using System;

namespace ControllerFusion.FlowCore
{
    public readonly struct Planar
    {
        public readonly float X, Z;
        public Planar(float x, float z) { X = x; Z = z; }
        internal double Length => Math.Sqrt((double)X * X + (double)Z * Z);
    }

    public static class AirSteering
    {
        // Positive yaw rotates +Z toward +X. Return only the change to submit to the motor.
        public static Planar Delta(Planar velocity, Planar target, float analog, float acceleration,
            float degreesPerSecond, float dt, bool wallLocked)
        {
            if (wallLocked || !(analog >= .1f && analog <= float.MaxValue &&
                acceleration > 0 && acceleration <= float.MaxValue &&
                degreesPerSecond > 0 && degreesPerSecond <= float.MaxValue &&
                dt > 0 && dt <= float.MaxValue)) return default;

            double speed = velocity.Length;
            double direction = target.Length;
            if (!(speed >= .1f && speed <= float.MaxValue && direction > 1e-6 && direction <= float.MaxValue))
                return default;

            double cross = (double)velocity.Z * target.X - (double)velocity.X * target.Z;
            double dot = (double)velocity.X * target.X + (double)velocity.Z * target.Z;
            double angle = Math.Atan2(Math.Abs(cross), dot);
            double inputTime = (double)Math.Min(1f, analog) * dt;
            // A rotation by theta changes velocity by a chord of length 2 v sin(theta/2).
            double chordLimit = 2 * Math.Asin(Math.Min(1, acceleration * inputTime / (2 * speed)));
            double turnLimit = degreesPerSecond * inputTime * (Math.PI / 180);
            double turn = Math.Min(angle, Math.Min(Math.PI / 2, Math.Min(chordLimit, turnLimit)));
            if (cross < 0) turn = -turn; // exact opposite, including negative zero, turns right
            double sin = Math.Sin(turn);
            double shift = Math.Cos(turn) - 1;
            double x = shift * velocity.X + sin * velocity.Z;
            double z = shift * velocity.Z - sin * velocity.X;
            if (Math.Abs(x) > float.MaxValue || Math.Abs(z) > float.MaxValue) return default;
            return new Planar((float)x, (float)z);
        }
    }
}
