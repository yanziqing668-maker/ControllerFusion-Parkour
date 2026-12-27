using UnityEngine;

namespace ControllerFusion.Samples
{
    // Presentation queries only. Wall admission and actual catches stay in the movement states.
    internal sealed class AirPoseProbe
    {
        private readonly ControllerFusionPlayer player;
        private readonly Collider[] nearbyBars = new Collider[8];

        internal AirPoseProbe(ControllerFusionPlayer player) => this.player = player;

        // Check the actual destination once at attachment. The same link can also lead
        // to a pole, so a short flight alone is not a reason to reach for a wall.
        internal int ReceivingSide(Vector3 destination, Vector3 right)
        {
            var origin = destination + Vector3.up * .72f;
            for (int side = -1; side <= 1; side += 2)
                if (Physics.Raycast(origin, right * side, out var hit, 1.05f, player.LayerData.GroundLayer,
                    QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.normal.y) < .25f &&
                    hit.collider.TryGetComponent<WallTraversalSurface>(out _)) return side;
            return 0;
        }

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
            // Keep the candidate through the final side-on approach, even on repeated
            // render frames immediately before the physics step confirms the catch.
            var shoulder = m.Position + Vector3.up * 1.37f;
            int count = Physics.OverlapCapsuleNonAlloc(shoulder, shoulder + dir * 1.45f,
                1.24f, nearbyBars, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            GripPreview preview = default;
            for (int i = 0; i < count; i++)
            {
                if (nearbyBars[i] is BoxCollider box && box.isTrigger &&
                    box.TryGetComponent(out SwingBar bar) && bar.isActiveAndEnabled)
                    preview.Consider(box, bar, m.Position, dir, m.PlanarSpeed, m.VerticalSpeed);
            }
            preview.Apply(contact, m.Position);
        }

        // Probe one turn ahead, including the recovery. Recheck from the
        // actual trajectory before each additional turn, after any air steering.
        internal bool HasTurnRoom(float seconds)
        {
            var m = player.Motion;
            int layers = player.LayerData.GroundLayer;
            const float radius = .32f;
            var feet = m.Position + Vector3.up * (radius + .04f);
            var from = feet;
            int steps = Mathf.CeilToInt(seconds / .10f);
            for (int i = 1; i <= steps; i++)
            {
                float t = seconds * i / steps;
                var to = feet + m.Velocity * t + Physics.gravity * (.5f * t * (t + Time.fixedDeltaTime));
                var delta = to - from;
                if (Physics.CapsuleCast(from, from + Vector3.up, radius, delta,
                    delta.magnitude, layers, QueryTriggerInteraction.Ignore)) return false;
                from = to;
            }
            return true;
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
