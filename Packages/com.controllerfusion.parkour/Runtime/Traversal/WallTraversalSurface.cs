using UnityEngine;

namespace ControllerFusion
{
    /// <summary>Opts a collider on this object into wall runs and wall jumps.</summary>
    [DisallowMultipleComponent]
    public sealed class WallTraversalSurface : MonoBehaviour
    {
        public SwingBar KickTarget { get; set; }
        public float CruiseSpeed { get; set; }

        // Solve once at takeoff. Leave the Motor and the ordinary grip probe in charge of flight.
        internal bool TryLaunch(Vector3 root, WallContact contact, out Vector3 velocity)
            => TryLaunch(root, contact, out velocity, out _);

        internal bool TryLaunch(Vector3 root, WallContact contact, out Vector3 velocity, out float seconds)
        {
            velocity = default;
            seconds = 0;
            if (!KickTarget || !KickTarget.isActiveAndEnabled) return false;
            Vector3 delta = KickTarget.transform.position - root;
            Vector3 flat = Vector3.ProjectOnPlane(delta,Vector3.up);
            float reach = flat.magnitude;
            if (reach < 7 || reach > 18 || Vector3.Dot(flat,contact.Normal) < .6f ||
                Vector3.Dot(flat.normalized,contact.Tangent) < .55f) return false;

            // Catch below the rod, slightly before its plane. Round flight time first,
            // then solve both velocity components for the same discrete physics sample.
            Vector3 axis = KickTarget.transform.forward;
            if (Vector3.Dot(axis,flat)<0) axis=-axis;
            Vector3 travel=flat-axis*SwingBar.CatchLead;
            float rise = delta.y-SwingBar.CatchHeight;
            if (rise < .65f || rise > 5.5f) return false;
            float g=Mathf.Max(.1f,-Physics.gravity.y);
            float dt=Time.fixedDeltaTime;
            float apex=Mathf.Sqrt(2*rise/g);
            float desired=Mathf.Max(travel.magnitude/21f,Mathf.Clamp(apex,.6f,1.05f));
            float time=Mathf.Ceil(desired/dt)*dt;
            seconds=time;
            velocity=travel/time+Vector3.up*(rise/time+.5f*g*(time+dt));
            return true;
        }

        public Vector3 DepartureVelocity { get; set; }
        public float TransferSpeed { get; set; }
        public float TransferSeconds { get; set; }
        public float TransferAlong { get; set; } = 8.2f;
        internal const float StandardSeconds = 1.25f;
        private Vector3 center, exitDirection;
        private float radius;
        private bool alignExit, crossWall;
        internal bool IsBend => radius > 0f;
        internal float RunSeconds { get; private set; } = StandardSeconds;

        // The lip is discovered by the climb probe anywhere along the wall.
        public void ConfigureBend(Vector3 worldCenter, float worldRadius, Vector3 exitTangent,
            float seconds, bool alignExit = false, bool crossWall = false)
        {
            center = transform.InverseTransformPoint(worldCenter);
            radius = worldRadius;
            this.alignExit = alignExit;
            this.crossWall = crossWall;
            exitDirection = transform.InverseTransformDirection(exitTangent.normalized);
            RunSeconds = Mathf.Max(StandardSeconds, seconds);
        }

        internal Vector3 Runout(Vector3 tangent, Vector3 normal)
        {
            if (crossWall) return -normal;
            Vector3 direction = transform.TransformDirection(exitDirection);
            return alignExit && Vector3.Dot(direction, tangent) > .9f ? direction : Vector3.zero;
        }

        internal Vector3 FaceNormal(Vector3 point, Vector3 normal)
        {
            if (radius <= 0) return normal;
            Vector3 radial = Vector3.ProjectOnPlane(point - transform.TransformPoint(center), Vector3.up);
            // The broad deck's end caps are support geometry, not a continuation of the arc.
            if (Mathf.Abs(radial.magnitude - radius) > .01f)
                return crossWall ? Vector3.zero : normal;
            radial.Normalize();
            float dot = Vector3.Dot(normal, radial);
            if (Mathf.Abs(dot) > .99f) return radial * Mathf.Sign(dot);
            return crossWall ? Vector3.zero : normal;
        }
    }
}
