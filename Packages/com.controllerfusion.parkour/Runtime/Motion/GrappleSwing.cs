using UnityEngine;

namespace ControllerFusion
{
    // The reel takes up slack as we approach. It can pull but never push.
    // Solve the next physics step at the cable limit, including Unity's pending gravity.
    internal static class GrappleSwing
    {
        internal static Vector3 Launch(Vector3 velocity, Vector3 toAnchor, GrappleSettings settings)
        {
            Vector3 forward = Vector3.ProjectOnPlane(toAnchor, Vector3.up).normalized;
            float boost = Mathf.Max(0, settings.forwardSpeed - Vector3.Dot(velocity, forward));
            velocity += forward * boost;
            velocity.y = Mathf.Max(settings.liftSpeed, velocity.y);
            return Vector3.ClampMagnitude(velocity, settings.speedLimit);
        }

        // A moving support can outrun the maximum correction in one step.
        // Break contact instead of stretching the cable or teleporting the body.
        internal static bool CanReach(float distance, float length, float dt, GrappleSettings settings) =>
            distance >= settings.minimumLength && distance <= settings.range &&
            distance <= length + settings.speedLimit * dt;

        internal static Vector3 Step(Vector3 toAnchor, Vector3 velocity, Vector3 input, Vector3 gravity,
            float elapsed, float dt, GrappleSettings settings, ref float length)
        {
            float distance = toAnchor.magnitude;
            if (dt <= 0 || distance < .001f) return velocity;
            Vector3 axis = toAnchor / distance;
            length = Mathf.Min(length, Mathf.Max(settings.minimumLength, distance));
            float pull = Mathf.Clamp01((settings.pullSeconds - elapsed) / dt);
            Vector3 drive = Vector3.ProjectOnPlane(input, axis) * settings.steeringAcceleration;
            Vector3 next = velocity + (gravity + drive + axis * (settings.pullAcceleration * pull)) * dt;
            next = Vector3.ClampMagnitude(next, settings.speedLimit);

            // Project only an outward violation. The chord corrects radial drift at
            // high speed without a joint, a teleport or a second Rigidbody writer.
            Vector3 predicted = next * dt - toAnchor;
            if (predicted.sqrMagnitude > length * length)
                next = (toAnchor + predicted.normalized * length) / dt;
            return Vector3.ClampMagnitude(next, settings.speedLimit) - gravity * dt;
        }
    }
}
