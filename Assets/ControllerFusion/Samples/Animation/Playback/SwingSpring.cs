using UnityEngine;

namespace ControllerFusion.Samples
{
    internal struct SwingSpring
    {
        internal Vector2 angle;
        Vector2 speed;

        // Integrate in substeps no longer than 1/120 s. Frequency is in rad/s.
        internal void Step(Vector2 target, float frequency, float damping, float dt)
        {
            speed += ((target - angle) * (frequency * frequency) - speed * (2 * damping * frequency)) * dt;
            angle += speed * dt;
        }
    }
}
