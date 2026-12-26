using UnityEngine;

namespace ControllerFusion
{
    // Both sight lines matter in third person. A camera above a parapet can see
    // a surface the character cannot reach with an unobstructed line.
    internal static class GrappleProbe
    {
        internal static bool Clear(Vector3 origin, Vector3 point, int layers)
        {
            var delta = point - origin;
            const float skin = .035f;
            return !Physics.Raycast(origin, delta, delta.magnitude - skin, layers, QueryTriggerInteraction.Ignore);
        }

        internal static bool TryFind(Vector3 origin, Transform view, int layers, GrappleSettings settings,
            out RaycastHit target)
        {
            target = default;
            if (!view) return false;
            float range = Mathf.Max(settings.minimumLength, settings.range);
            float reach = range + Vector3.Distance(origin, view.position);
            int steps = Mathf.CeilToInt(settings.aimAssist / 3f);
            float best = float.PositiveInfinity;
            // Try the centre column first. In peripheral columns a small miss
            // is cheaper than turning toward an unrelated side wall.
            int sides = settings.aimAssist > 0 && settings.sideAssist > 0 ? 2 : 0;
            for (int column = 0; column <= sides; column++)
            {
                float yaw = column == 0 ? 0 : column == 1 ? -settings.sideAssist : settings.sideAssist;
                var forward = Quaternion.AngleAxis(yaw, view.up) * view.forward;
                for (int i = 0; i <= steps; i++)
                {
                    float degrees = i == 0 ? 0 : settings.aimAssist * i / steps;
                    Vector3 direction = Quaternion.AngleAxis(-degrees, view.right) * forward;
                    if (!Physics.Raycast(view.position, direction, out var hit, reach, layers,
                        QueryTriggerInteraction.Ignore)) continue;
                    hit = PreferUnderside(hit, origin, view.position, settings.minimumRise, layers);
                    Vector3 delta = hit.point - origin;
                    float distance = delta.magnitude;
                    if (delta.y < settings.minimumRise || distance < settings.minimumLength || distance > range ||
                        Vector3.Dot(delta, view.forward) <= 0 || hit.normal.y > .6f ||
                        (hit.rigidbody && !hit.rigidbody.isKinematic)) continue;
                    float score = distance + degrees * .32f;
                    if (score >= best || !Clear(origin, hit.point, layers)) continue;
                    target = hit;
                    if (column == 0 && i == 0) return true;
                    best = score;
                }
                if (column == 0 && target.collider) return true;
            }
            return target.collider != null;
        }

        // Prefer a visible underside at the same lip. Attaching to the front
        // instead would cut the cable as soon as the player passed beneath it.
        private static RaycastHit PreferUnderside(RaycastHit hit, Vector3 origin, Vector3 eye,
            float minimumRise, int layers)
        {
            float rise = hit.point.y - origin.y;
            if (rise <= minimumRise || Mathf.Abs(hit.normal.y) >= .25f) return hit;
            var below = hit.point - hit.normal * .1f;
            below.y = origin.y;
            if (hit.collider.Raycast(new Ray(below, Vector3.up), out var underside, rise) &&
                underside.normal.y < -.6f && underside.point.y - origin.y >= minimumRise &&
                Clear(eye, underside.point, layers))
                return underside;
            return hit;
        }
    }
}
