using UnityEngine;

namespace ControllerFusion
{
    public readonly struct WallContact
    {
        public WallTraversalSurface Surface { get; }
        public Vector3 Normal { get; }
        public Vector3 Tangent { get; }
        public float Distance { get; }
        public int Side => Vector3.Dot(Vector3.Cross(Vector3.up, Tangent), Normal) > 0f ? -1 : 1;

        internal WallContact(WallTraversalSurface surface, Vector3 normal, Vector3 tangent, float distance)
        {
            Surface = surface;
            Normal = normal;
            Tangent = tangent;
            Distance = distance;
        }
    }

    /// <summary>Samples an opted-in wall at capsule height using the Motor's physics pose.</summary>
    public sealed class WallContactProbe
    {
        private readonly CapsuleCollider capsule;
        private readonly int layers;

        public WallContactProbe(CapsuleCollider capsule, int layers)
        {
            this.capsule = capsule;
            this.layers = layers;
        }

        public float Radius => capsule.radius * Mathf.Max(
            Mathf.Abs(capsule.transform.lossyScale.x), Mathf.Abs(capsule.transform.lossyScale.z));

        public bool TryStartRun(MotionSnapshot motion, Vector3 heading, WallTraversalSurface previousRun,
            WallTraversalSurface previousKick, out WallContact contact)
        {
            Vector3 side = Vector3.Cross(Vector3.up, heading);
            bool left = TryCast(motion, -side, heading, 0.38f, out WallContact leftContact) &&
                CanRunOn(leftContact, heading, previousRun, previousKick);
            bool right = TryCast(motion, side, heading, 0.38f, out WallContact rightContact) &&
                CanRunOn(rightContact, heading, previousRun, previousKick);

            contact = left && (!right || leftContact.Distance <= rightContact.Distance) ? leftContact : rightContact;
            return left || right;
        }

        public bool TryFollow(MotionSnapshot motion, WallContact previous, out WallContact contact)
        {
            return TryCast(motion, -previous.Normal, previous.Tangent, 0.42f, out contact, allowLowerContact: true) &&
                contact.Surface == previous.Surface && Vector3.Dot(contact.Normal, previous.Normal) >= 0.82f;
        }

        internal bool TryConfirmBend(MotionSnapshot motion, WallContact previous, out WallContact contact)
        {
            contact = default;
            if (!previous.Surface || !previous.Surface.IsBend) return false;
            // Look slightly forward, never behind an exposed end cap. Same reach and normal limits.
            var forwardRay = (-previous.Normal + previous.Tangent * .08f).normalized;
            return TryCast(motion, forwardRay, previous.Tangent, .42f, out contact, allowLowerContact: true)
                && contact.Surface == previous.Surface && Vector3.Dot(contact.Normal, previous.Normal) >= .82f;
        }

        public bool TryFindNearby(MotionSnapshot motion, Vector3 heading, WallTraversalSurface previousKick,
            out WallContact contact, bool allowLowerContact = false)
        {
            contact = default;
            for (int angle = 0; angle < 360; angle += 45)
            {
                Vector3 direction = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                if (TryCast(motion, direction, heading, 0.25f, out WallContact candidate, allowLowerContact) &&
                    candidate.Surface != previousKick && Vector3.Dot(heading, candidate.Normal) < 0.3f &&
                    (contact.Surface == null || candidate.Distance < contact.Distance))
                {
                    contact = candidate;
                }
            }
            return contact.Surface != null;
        }

        public bool HasFloor(MotionSnapshot motion, float clearance)
        {
            const float rayLift = 0.3f;
            return Physics.Raycast(motion.Position + Vector3.up * rayLift, Vector3.down,
                out RaycastHit hit, rayLift + clearance, layers, QueryTriggerInteraction.Ignore) &&
                hit.normal.y >= 0.6f;
        }

        private static bool CanRunOn(WallContact contact, Vector3 heading, WallTraversalSurface previousRun,
            WallTraversalSurface previousKick)
        {
            return contact.Surface != previousRun && contact.Surface != previousKick &&
                Vector3.Dot(heading, contact.Tangent) >= 0.75f;
        }

        private bool TryCast(MotionSnapshot motion, Vector3 direction, Vector3 heading, float reach,
            out WallContact contact, bool allowLowerContact = false)
        {
            contact = default;
            Vector3 scale = capsule.transform.lossyScale;
            Vector3 origin = motion.Position + motion.Rotation * Vector3.Scale(capsule.center, scale);
            // Keep the same perpendicular reach for oblique rays at up to 45 degrees.
            float rayLength = (Radius + reach) * Mathf.Sqrt(2f);
            if (!Physics.Raycast(origin, direction, out RaycastHit hit, rayLength, layers, QueryTriggerInteraction.Ignore))
            {
                if (!allowLowerContact)
                    return false;

                // Near the top edge, the lower capsule can still be beside the wall after the center clears it.
                float halfCylinder = Mathf.Max(0f, capsule.height * Mathf.Abs(scale.y) * 0.5f - Radius);
                if (halfCylinder <= Mathf.Epsilon ||
                    !Physics.Raycast(origin - Vector3.up * halfCylinder, direction, out hit, rayLength,
                        layers, QueryTriggerInteraction.Ignore))
                    return false;
            }

            if (Mathf.Abs(hit.normal.y) > 0.26f ||
                !hit.collider.TryGetComponent(out WallTraversalSurface surface) || !surface.isActiveAndEnabled)
            {
                return false;
            }

            Vector3 normal = surface.FaceNormal(hit.point, Vector3.ProjectOnPlane(hit.normal, Vector3.up).normalized);
            float distance = Vector3.Dot(origin - hit.point, normal);
            if (distance <= 0f || distance > Radius + reach)
                return false;

            Vector3 tangent = Vector3.Cross(Vector3.up, normal);
            if (Vector3.Dot(tangent, heading) < 0f)
                tangent = -tangent;

            contact = new WallContact(surface, normal, tangent, distance);
            return true;
        }
    }
}
