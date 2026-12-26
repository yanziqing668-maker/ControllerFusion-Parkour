using UnityEngine;

namespace ControllerFusion.Samples
{
    // Presentation queries only. Wall admission and actual catches stay in the movement states.
    internal sealed class AirPoseProbe
    {
        private readonly ControllerFusionPlayer player;
        private readonly Collider[] nearbyBars = new Collider[8];

        internal AirPoseProbe(ControllerFusionPlayer player) => this.player = player;

        // Reserve roughly one second of fall for the complete forward rotation.
        // Probe the flight corridor as well as the floor immediately below.
        internal bool RoomForWallRoll()
        {
            var motion = player.Motion;
            if (!player.Flow.SprintHeld || motion.PlanarSpeed < 6 || motion.VerticalSpeed < -1) return false;
            var planar = Vector3.ProjectOnPlane(motion.Velocity, Vector3.up);
            // A catch before the apex needs the arms clear, even over a deep void.
            Vector3 shoulder=motion.Position+Vector3.up*1.5f;
            int nearby=Physics.OverlapCapsuleNonAlloc(shoulder,shoulder+planar*.6f,1.25f,
                nearbyBars,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide);
            for(int i=0;i<nearby;i++)
                if (nearbyBars[i].TryGetComponent(out SwingBar bar) && bar.isActiveAndEnabled)
                    return false;
            const float time = .98f; // AirCurve.Front ends at .98 s.
            float drop = .5f * Mathf.Abs(Physics.gravity.y) * time * time - motion.VerticalSpeed * time + .4f;
            int layers = player.LayerData.GroundLayer;
            for (int i = 0; i <= 8; i++)
            {
                var origin = motion.Position + planar * (time * i / 8) + Vector3.up * .1f;
                if (Physics.Raycast(origin, Vector3.down, drop + .1f, layers, QueryTriggerInteraction.Ignore))
                    return false;
            }
            return true;
        }

        internal void AnticipateGrip(GroundContact contact)
        {
            var m = player.Motion;
            if (m.PlanarSpeed < 5 || m.VerticalSpeed < -6) return;
            var dir = Vector3.ProjectOnPlane(m.Velocity, Vector3.up).normalized;
            var right = Vector3.Cross(Vector3.up, dir);
            // Keep the candidate through the final side-on approach, even on repeated
            // render frames immediately before the physics step confirms the catch.
            var shoulder = m.Position + Vector3.up * 1.37f;
            int count = Physics.OverlapCapsuleNonAlloc(shoulder, shoulder + dir * 1.45f,
                1.24f, nearbyBars, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                var c = nearbyBars[i];
                if (!c.TryGetComponent(out SwingBar bar) || !bar.isActiveAndEnabled) continue;
                Vector3 delta = c.bounds.center - m.Position;
                float lead = Vector3.Dot(delta, dir), side = Vector3.Dot(delta, right);
                if (!bar.Vertical && bar.FreeSwing && c is BoxCollider box)
                {
                    var span = box.transform.right;
                    float along = Vector3.Dot(delta, span);
                    if (Mathf.Abs(along) + .32f > box.size.x * Mathf.Abs(box.transform.lossyScale.x) * .5f ||
                        Mathf.Abs(Vector3.Dot(dir, span)) > .46f || delta.y < 1.25f || delta.y > 2.45f) continue;
                    float distance = Vector3.Dot(delta - span * along, dir);
                    if (distance < .46f || distance > 2.4f) continue;
                    float amount = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(2.4f, .87f, distance));
                    var point = c.bounds.center - span * along;
                    contact.ReachPole(point - right * .24f, false, amount * .85f);
                    contact.ReachPole(point + right * .24f, true, amount * .85f);
                    break;
                }
                if (!bar.Vertical) continue;
                if (lead < .05f || lead > 2.45f || Mathf.Abs(side) > 1.1f) continue;
                bool useRight = Mathf.Abs(side) < .08f ? !bar.PreferLeft : side > 0;
                float range = Mathf.Abs(side) < .64f ? .88f : .45f;
                float reach = Mathf.SmoothStep(0, 1, 1 - (lead - range) / (m.PlanarSpeed * .17f));
                contact.ReachPole(c.ClosestPoint(m.Position + Vector3.up * 1.49f), useRight, reach * .94f);
                break;
            }
        }

        internal float TimeToSurface(LayerMask layers)
        {
            var m = player.Motion;
            var from = m.Position + Vector3.up * .04f;
            for (int i = 1; i <= 9; i++)
            {
                float t = i * .09f;
                var next = m.Position + Vector3.up * .04f + m.Velocity * t + Physics.gravity * (.5f * t * (t + Time.fixedDeltaTime));
                if (Physics.Linecast(from, next, out var hit, layers, QueryTriggerInteraction.Ignore))
                    return t - .09f + .09f * hit.distance / Mathf.Max(.001f, Vector3.Distance(from, next));
                from = next;
            }
            return -1;
        }
    }
}
