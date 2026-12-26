using UnityEngine;

namespace ControllerFusion
{
    public enum LowClimbFailure
    {
        None,
        UnsupportedCapsule,
        NoStartingSupport,
        NoWall,
        InvalidWall,
        NoLedge,
        HeightOutOfRange,
        InsufficientTop,
        BlockedStandingPose,
        BlockedPath,
        PoseControlUnavailable,
        NoLandingSupport,
        AnimationTimeout
    }

    /// <summary>Finds a reachable wall, its upper surface and a clear standing pose.</summary>
    public sealed class LowClimbProbe
    {
        private readonly CapsuleCollider capsule;
        private readonly LowClimbProfile profile;
        private readonly Collider[] overlaps = new Collider[16];
        private readonly RaycastHit[] sweepHits = new RaycastHit[16];
        private readonly Vector3 center;
        private readonly float radius;
        private readonly float halfCylinder;
        private readonly float standingHeight;
        private readonly Vector3 standingCenter;
        private const float VaultHeight = 0.76f;

        public LowClimbFailure LastFailure { get; private set; }

        public LowClimbProbe(CapsuleCollider capsule, LowClimbProfile profile)
        {
            this.capsule = capsule;
            this.profile = profile;

            standingHeight = capsule.height;
            standingCenter = capsule.center;
            Vector3 scale = capsule.transform.lossyScale;
            center = Vector3.Scale(capsule.center, scale);
            radius = capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            halfCylinder = Mathf.Max(0f, capsule.height * Mathf.Abs(scale.y) * 0.5f - radius);
        }

        public bool TryFind(MotionSnapshot start, out LowClimbTarget target, bool airborne = false, bool hang = false, bool allowRise = false)
        {
            target = default;
            LastFailure = LowClimbFailure.None;

            if (capsule.direction != 1)
                return Reject(LowClimbFailure.UnsupportedCapsule);
            float baseHeight = start.Position.y;
            if (!airborne)
            {
                if (!TrySupport(start.Position, out RaycastHit startingSupport))
                    return Reject(LowClimbFailure.NoStartingSupport);
                baseHeight = startingSupport.point.y;
            }

            Vector3 forward = start.Rotation * Vector3.forward;
            float originHeight = airborne ? -0.12f : profile.MinimumHeight - profile.Clearance;
            Vector3 origin = start.Position + Vector3.up * originHeight - forward * radius;
            if (!TryRay(origin, forward, profile.Reach + radius, profile.ObstacleLayers, out RaycastHit wall))
            {
                if (!hang)
                    return Reject(LowClimbFailure.NoWall);
                // A suspended rail can be reachable by hand with no wall in front of the feet.
                for (float offset = 0.20f; offset <= 1.41f; offset += 0.15f)
                {
                    if (TryRay(origin + Vector3.up * offset, forward, profile.Reach + radius,
                            profile.ObstacleLayers, out wall))
                        break;
                }
                if (!wall.collider)
                    return Reject(LowClimbFailure.NoWall);
            }

            Vector3 normal = Vector3.ProjectOnPlane(wall.normal, Vector3.up);
            if (normal.sqrMagnitude < 0.9f || !IsStable(wall.collider))
                return Reject(LowClimbFailure.InvalidWall);
            normal.Normalize();

            if (Vector3.Angle(-normal, forward) > profile.ApproachAngle ||
                Mathf.Abs(wall.normal.y) > Mathf.Sin(profile.TopSlope * Mathf.Deg2Rad))
                return Reject(LowClimbFailure.InvalidWall);

            Quaternion facing = Quaternion.LookRotation(-normal, Vector3.up);
            if (!airborne)
            {
                if (TryVault(start, wall, normal, facing, baseHeight, out target, out bool thinSill))
                    return true;
                if (thinSill)
                    return Reject(LowClimbFailure.BlockedPath);
            }

            float maxRise = airborne && !hang ? profile.MaximumLowHeight : profile.MaximumHeight;
            float probeHeight = baseHeight + maxRise + profile.Clearance;
            float topDistance = maxRise + 2f * profile.Clearance + (airborne ? 0.12f : 0f);
            Vector3 edgeProbe = wall.point - normal * profile.Clearance;
            edgeProbe.y = probeHeight;
            if (!TryTop(edgeProbe, topDistance, out RaycastHit edge) || !IsStable(edge.collider))
                return Reject(LowClimbFailure.NoLedge);

            float rise = edge.point.y - baseHeight;
            if (rise < (airborne ? 0.04f : profile.MinimumHeight) || rise > maxRise)
                return Reject(LowClimbFailure.HeightOutOfRange);

            Vector3 standProbe = edgeProbe - normal * (radius + profile.LandingInset);
            if (!TryStandingFootprint(standProbe, topDistance, normal, facing, edge.point.y,
                    out RaycastHit standingSupport))
                return Reject(LowClimbFailure.InsufficientTop);

            Vector3 ledge = new Vector3(wall.point.x, edge.point.y, wall.point.z);
            Vector3 aligned = ledge + normal * (radius + profile.Clearance);
            aligned.y = start.Position.y;
            Vector3 standing = standingSupport.point;
            Vector3 lifted = aligned;
            lifted.y = Mathf.Max(standing.y, ledge.y + profile.Clearance);

            if (!IsPoseClear(standing, facing))
                return Reject(LowClimbFailure.BlockedStandingPose);
            // B checks whether the wall continues at the next height before choosing the clip.
            Vector3 upperWallOrigin = origin;
            upperWallOrigin.y = baseHeight + profile.MaximumLowHeight;
            bool hasUpperWall = TryRay(upperWallOrigin, forward, profile.Reach + radius, profile.ObstacleLayers,
                out RaycastHit upperWall) && upperWall.collider == wall.collider;
            bool high = rise > profile.MaximumLowHeight;
            if (hang)
            {
                if (rise > (allowRise ? 2.12f : 1.30f))
                    return Reject(LowClimbFailure.HeightOutOfRange);
                if (TryTop(start.Position + Vector3.up * profile.Clearance, 3f, out RaycastHit floor))
                    high = edge.point.y - floor.point.y > profile.MaximumLowHeight;
                if (!high)
                    return false;
            }
            if (high && !hang && !hasUpperWall)
                return Reject(LowClimbFailure.InvalidWall);
            Vector3 handAnchor = ledge + facing * (high ? profile.HighHandOffset : profile.HandOffset);
            if (!high)
            {
                // The low climb travels to its right after the hand match. Leave room beside a higher tread.
                Vector3 right = facing * Vector3.right;
                if (TryTop(edgeProbe + right * (radius + 0.12f), topDistance, out RaycastHit adjacent) &&
                    adjacent.collider != edge.collider &&
                    adjacent.point.y > edge.point.y + profile.SurfaceHeightTolerance)
                {
                    float gap = Vector3.Dot(start.Position - ledge, normal);
                    float approach = Mathf.InverseLerp(radius, profile.Reach, gap);
                    handAnchor -= right * (radius * Mathf.Lerp(0.55f, 0.85f, approach));
                }
            }
            Vector3 footAnchor = ledge + facing * profile.HighFootOffset;
            target = new LowClimbTarget(wall.collider, standingSupport.collider, normal, ledge,
                handAnchor, footAnchor, standing, facing, high);
            if (!CanMoveTraversal(start.Position, aligned, facing, target) ||
                !CanMoveTraversal(aligned, lifted, facing, target) ||
                !CanMoveTraversal(lifted, standing, facing, target))
                return Reject(LowClimbFailure.BlockedPath);
            return true;
        }

        private bool TryVault(MotionSnapshot start, RaycastHit wall, Vector3 normal,
            Quaternion facing, float baseHeight, out LowClimbTarget target, out bool thinSill)
        {
            target = default;
            thinSill = false;
            float thicknessLimit = profile.VaultMaximumThickness;
            Vector3 backProbe = wall.point - normal * (thicknessLimit + profile.Clearance);
            if (!TryRay(backProbe, normal, thicknessLimit + profile.Clearance, profile.ObstacleLayers,
                    out RaycastHit rear) || rear.collider != wall.collider ||
                Vector3.Dot(rear.normal, -normal) < 0.75f ||
                Vector3.Dot(rear.point - wall.point, -normal) > thicknessLimit)
                return false;

            // Search from the sill upward, so a separate lintel cannot become the vault target.
            Vector3 sillProbe = wall.point - normal * profile.Clearance;
            RaycastHit top = default;
            for (float y = profile.MinimumHeight + profile.Clearance;
                y < profile.VaultMaximumHeight + profile.Clearance + 0.1f; y += 0.1f)
            {
                sillProbe.y = baseHeight + y;
                if (TryTop(sillProbe, y, out top) && top.collider == wall.collider)
                    break;
                top = default;
            }
            if (!top.collider || top.point.y - baseHeight < profile.MinimumHeight ||
                top.point.y - baseHeight > profile.VaultMaximumHeight)
                return false;

            thinSill = true;
            Vector3 landingProbe = rear.point - normal * profile.VaultLandingInset;
            landingProbe.y = top.point.y + profile.Clearance;
            if (!TryTop(landingProbe, profile.VaultMaximumHeight + 0.45f, out RaycastHit landing) ||
                landing.point.y > baseHeight + 0.25f || landing.point.y < baseHeight - 0.35f ||
                !TryStandingFootprint(landingProbe, profile.VaultMaximumHeight + 0.45f, normal,
                    facing, landing.point.y, out _) || !IsPoseClear(landing.point, facing))
                return false;

            Vector3 ledge = new Vector3(wall.point.x, top.point.y, wall.point.z);
            Vector3 overFront = ledge + normal * (radius + profile.Clearance);
            overFront.y += profile.Clearance;
            Vector3 overBack = landing.point;
            overBack.y = overFront.y;
            // A mesh containing both sill and lintel stays blocking during the sweep.
            if (!CanMoveTraversal(start.Position, overFront, facing, default, true) ||
                !CanMoveTraversal(overFront, overBack, facing, default, true) ||
                !CanMoveTraversal(overBack, landing.point, facing, default, true))
                return false;

            target = new LowClimbTarget(wall.collider, landing.collider, normal, ledge,
                ledge, default, landing.point, facing, false, true);
            return true;
        }

        public bool TryFindHangCorner(LowClimbTarget current, Vector3 from, Vector3 side,
            out LowClimbTarget next, out Vector3 waypoint)
        {
            const float scanLength = 0.8f;
            next = default;
            waypoint = default;
            for (int sample = 0; sample < 3; sample++)
            {
                // Look back along the ledge from outside its end, at several depths into the top.
                float inset = 0.24f + sample * 0.09f;
                Vector3 origin = current.Edge + side * scanLength -
                    current.WallNormal * inset - Vector3.up * 0.09f;
                if (!TryRay(origin, -side, scanLength, profile.ObstacleLayers, out RaycastHit face) ||
                    face.collider != current.Wall || Mathf.Abs(face.normal.y) > 0.17f)
                    continue;

                Vector3 normal = Vector3.ProjectOnPlane(face.normal, Vector3.up).normalized;
                float along = Vector3.Dot(normal, side);
                if (along < 0.7f || Mathf.Abs(Vector3.Dot(normal, current.WallNormal)) > 0.6f)
                    continue;

                // Intersect the new face with the current ledge line to find the outside turn.
                float distance = Vector3.Dot(face.point - current.Edge, normal) / along;
                if (distance < -0.04f || distance > 0.55f)
                    continue;

                Vector3 edgeCorner = current.Edge + side * distance;
                Vector3 approach = face.point + normal * (radius + 2f * profile.Clearance);
                approach.y = from.y + 0.35f;
                Quaternion facing = Quaternion.LookRotation(-normal, Vector3.up);
                if (!TryFind(new MotionSnapshot(approach, Vector3.zero, facing), out LowClimbTarget candidate,
                        true, true) || candidate.Wall != current.Wall ||
                    Mathf.Abs(candidate.Edge.y - current.Edge.y) >= 0.20f ||
                    Vector3.Dot(candidate.WallNormal, normal) < 0.9f)
                    continue;

                Vector3 outside = edgeCorner + (current.WallNormal + normal) * (radius + 2f * profile.Clearance);
                outside.y = from.y;
                if (!CanMoveTraversal(from, outside, facing, default) ||
                    !CanMoveTraversal(outside, HangPosition(candidate), facing, default))
                    continue;

                next = candidate;
                waypoint = outside;
                return true;
            }
            return false;
        }

        public Vector3 HandOnEdge(LowClimbTarget target, float lateral)
        {
            Vector3 edge = target.Edge + target.Facing * Vector3.right * lateral;
            Vector3 inside = edge - target.WallNormal * profile.Clearance;
            if (TryTop(inside + Vector3.up * 0.25f, 0.5f, out RaycastHit top))
                return new Vector3(edge.x, top.point.y + 0.02f, edge.z) + target.WallNormal * 0.02f;
            return target.Edge + Vector3.up * 0.02f;
        }

        public Vector3 HangPosition(LowClimbTarget target) =>
            target.Edge + target.WallNormal * (radius + profile.Clearance) - Vector3.up * 1.37f;

        public bool TryDropLanding(Vector3 position, Quaternion facing, out Vector3 standing)
        {
            standing = position;
            if (!TryTop(position + Vector3.up * 0.5f, 0.55f, out RaycastHit support) ||
                !IsStable(support.collider) || position.y > support.point.y + 0.04f)
                return false;

            standing.y = support.point.y;
            return IsPoseClear(standing, facing);
        }

        internal void BeginSlide()
        {
            SetVaultPosture(true);
            var local = capsule.center;
            local.y = capsule.height * .5f + .05f;
            capsule.center = local;
        }

        public void SetVaultPosture(bool compact)
        {
            capsule.height = compact ? Mathf.Min(standingHeight, VaultHeight) : standingHeight;
            capsule.center = standingCenter - Vector3.up * ((standingHeight - capsule.height) * 0.5f);
        }

        public Vector3 LimitVaultApproach(Vector3 from, Vector3 next, LowClimbTarget target)
        {
            Vector3 normal = target.WallNormal;
            float before = Vector3.Dot(from - target.Edge, normal);
            float after = Vector3.Dot(next - target.Edge, normal);
            float capsuleBottom = next.y + center.y - halfCylinder - radius;
            if (before >= 0f && after < before && capsuleBottom < target.Edge.y + profile.CollisionSkin)
                next += normal * Mathf.Max(0f, Mathf.Min(before, radius) - after);
            return next;
        }

        public bool HasCloseSupport(Vector3 root)
        {
            return TrySupport(root, out RaycastHit hit) && IsCompatibleTop(hit, root.y);
        }

        public bool IsStandingValid(LowClimbTarget target, Vector3 position, Quaternion rotation)
        {
            if (!target.Support || !IsPoseClear(position, rotation))
                return false;

            Vector3 probe = position + Vector3.up * (profile.SurfaceHeightTolerance + profile.Clearance);
            if (!TryStandingFootprint(probe, profile.SupportReach + profile.Clearance,
                    target.WallNormal, rotation, target.Standing.y, out RaycastHit support) ||
                support.collider != target.Support)
                return false;

            // Grounded's existing vertical float settles the remaining height after foot placement.
            float heightAboveTop = position.y - support.point.y;
            float slopeHeightAcrossFoot = radius * Vector3.ProjectOnPlane(support.normal, Vector3.up).magnitude;
            return heightAboveTop >= -(profile.SurfaceHeightTolerance + slopeHeightAcrossFoot) &&
                heightAboveTop <= profile.LandingSupportReach &&
                IsPoseClear(support.point, rotation);
        }

        public bool CanMoveTraversal(Vector3 from, Vector3 to, Quaternion rotation, LowClimbTarget target, bool compact = false)
        {
            // The wall and top are intentional contacts during a climb; other obstacles remain blocking.
            GetCapsule(to, rotation, out Vector3 top, out Vector3 bottom, out float queryRadius, compact);
            int count = Physics.OverlapCapsuleNonAlloc(top, bottom, queryRadius, overlaps,
                profile.ObstacleLayers, QueryTriggerInteraction.Ignore);
            if (count == overlaps.Length)
                return false;
            for (int i = 0; i < count; i++)
            {
                if (BlocksTraversal(overlaps[i], target))
                    return false;
            }

            Vector3 delta = to - from;
            float distance = delta.magnitude;
            if (distance <= Mathf.Epsilon)
                return true;

            GetCapsule(from, rotation, out top, out bottom, out queryRadius, compact);
            count = Physics.CapsuleCastNonAlloc(top, bottom, queryRadius, delta / distance,
                sweepHits, distance, profile.ObstacleLayers, QueryTriggerInteraction.Ignore);
            if (count == sweepHits.Length)
                return false;
            for (int i = 0; i < count; i++)
            {
                if (BlocksTraversal(sweepHits[i].collider, target))
                    return false;
            }
            return true;
        }

        private bool BlocksTraversal(Collider collider, LowClimbTarget target)
        {
            return !IsOwn(collider) &&
                (target.IsVault || (collider != target.Wall && collider != target.Support));
        }

        internal bool IsPoseClear(Vector3 root, Quaternion rotation)
        {
            GetCapsule(root, rotation, out Vector3 top, out Vector3 bottom, out float queryRadius);
            int count = Physics.OverlapCapsuleNonAlloc(top, bottom, queryRadius, overlaps,
                profile.ObstacleLayers, QueryTriggerInteraction.Ignore);
            if (count == overlaps.Length)
                return false;
            for (int i = 0; i < count; i++)
            {
                if (!IsOwn(overlaps[i]))
                    return false;
            }
            return true;
        }

        private void GetCapsule(Vector3 root, Quaternion rotation, out Vector3 top, out Vector3 bottom,
            out float queryRadius, bool compact = false)
        {
            float skin = Mathf.Min(profile.CollisionSkin, radius * 0.25f);
            queryRadius = Mathf.Max(0.01f, radius - skin);
            float compactHalf = Mathf.Max(0f, VaultHeight * Mathf.Abs(capsule.transform.lossyScale.y) * 0.5f - radius);
            float half = compact ? Mathf.Min(halfCylinder, compactHalf) : halfCylinder;
            float queryHalfCylinder = Mathf.Max(0f, half - skin);
            Vector3 worldCenter = root + rotation * (center - Vector3.up * (halfCylinder - half));
            Vector3 axis = rotation * Vector3.up * queryHalfCylinder;
            top = worldCenter + axis;
            bottom = worldCenter - axis;
        }

        private bool TrySupport(Vector3 root, out RaycastHit hit)
        {
            return TryTop(root + Vector3.up * profile.Clearance,
                profile.SupportReach + profile.Clearance, out hit);
        }

        private bool TryStandingFootprint(Vector3 origin, float distance, Vector3 wallNormal,
            Quaternion facing, float expectedHeight, out RaycastHit centerHit)
        {
            centerHit = default;
            if (!TryTop(origin, distance, out centerHit) ||
                !IsStable(centerHit.collider) ||
                (Mathf.Abs(centerHit.point.y - expectedHeight) > profile.SurfaceHeightTolerance &&
                 Vector3.Angle(centerHit.normal, Vector3.up) <= profile.TopSlope))
                return false;

            float footprint = Mathf.Max(0.04f, radius * 0.75f);
            Vector3 lateral = facing * Vector3.right * (radius * 0.55f);
            return HasCompatibleTop(origin + lateral, distance, centerHit) &&
                HasCompatibleTop(origin - lateral, distance, centerHit) &&
                HasCompatibleTop(origin + wallNormal * footprint, distance, centerHit) &&
                HasCompatibleTop(origin - wallNormal * footprint, distance, centerHit);
        }

        private bool HasCompatibleTop(Vector3 origin, float distance, RaycastHit centerHit)
        {
            return TryTop(origin, distance, out RaycastHit hit) && IsStable(hit.collider) &&
                Mathf.Abs(Vector3.Dot(hit.point - centerHit.point, centerHit.normal)) <= profile.SurfaceHeightTolerance;
        }

        private bool IsCompatibleTop(RaycastHit hit, float expectedHeight)
        {
            return IsStable(hit.collider) &&
                Mathf.Abs(hit.point.y - expectedHeight) <= profile.SurfaceHeightTolerance;
        }

        private bool TryTop(Vector3 origin, float distance, out RaycastHit hit)
        {
            return TryRay(origin, Vector3.down, distance, profile.SupportLayers, out hit) &&
                Vector3.Angle(hit.normal, Vector3.up) <= 25f;
        }

        private bool TryRay(Vector3 origin, Vector3 direction, float distance, int layers, out RaycastHit hit)
        {
            hit = default;
            int count = Physics.RaycastNonAlloc(origin, direction, sweepHits, distance, layers,
                QueryTriggerInteraction.Ignore);
            if (count == sweepHits.Length)
                return false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit candidate = sweepHits[i];
                if (IsOwn(candidate.collider) || (hit.collider != null && candidate.distance >= hit.distance))
                    continue;
                hit = candidate;
            }
            return hit.collider != null;
        }

        private bool IsStable(Collider candidate)
        {
            Rigidbody attachedBody = candidate ? candidate.attachedRigidbody : null;
            return candidate && (attachedBody == null || attachedBody.isKinematic);
        }

        private bool IsOwn(Collider candidate)
        {
            return candidate && ((capsule.attachedRigidbody && candidate.attachedRigidbody == capsule.attachedRigidbody) ||
                candidate.transform.IsChildOf(capsule.transform));
        }

        private bool Reject(LowClimbFailure failure)
        {
            LastFailure = failure;
            return false;
        }
    }
}
