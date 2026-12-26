using UnityEngine;

namespace ControllerFusion.Samples
{
    // One render sample. Never locks a gameplay target or starts a swing.
    internal struct GripPreview
    {
        internal Vector3 Anchor { get; private set; }
        internal Vector3 Right { get; private set; }
        internal float Weight { get; private set; }
        private BoxCollider selected;
        private float distance;
        private bool pole, useRight;

        internal void Consider(BoxCollider box, SwingBar bar, Vector3 position, Vector3 dir,
            float speed, float verticalSpeed)
        {
            Vector3 point, right;
            float travel, weight;
            bool rightHand = false;
            if (bar.Vertical)
            {
                point = box.transform.TransformPoint(box.center);
                right = Vector3.Cross(Vector3.up, dir);
                var delta = point - position;
                travel = Vector3.Dot(delta, dir);
                float side = Vector3.Dot(delta, right);
                if (travel < .05f || travel > 2.45f || Mathf.Abs(side) > 1.1f) return;
                rightHand = Mathf.Abs(side) < .08f ? !bar.PreferLeft : side > 0;
                float range = Mathf.Abs(side) < .64f ? .88f : .45f;
                // At relay speeds the time window starts outside the search volume.
                // Start at zero at the actual gate, including when the pole is off-centre.
                float start = Mathf.Min(2.45f, range + speed * .17f);
                weight = .94f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, range, travel));
            }
            else
            {
                if (!bar.FreeSwing || verticalSpeed < -4 ||
                    !SwingBar.TryProjectCrossbar(box, position, dir, out point, out var facing)) return;
                var delta = point - position;
                float lead = Vector3.Dot(delta, facing);
                if (lead < bar.MinimumCrossbarLead || lead > 2.4f || delta.y < 1.25f || delta.y > 2.45f) return;
                // Match the facing at capture, including approaches from behind the bar.
                right = Vector3.Cross(Vector3.up, facing);
                travel = lead / Vector3.Dot(dir, facing);
                weight = .85f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(2.4f, .87f, lead));
            }

            // Overlap queries are unordered. Prefer the first target along the flight path.
            if (weight <= 0 || (selected && (travel > distance ||
                (travel == distance && box.GetInstanceID() >= selected.GetInstanceID())))) return;
            selected = box;
            distance = travel;
            pole = bar.Vertical;
            useRight = rightHand;
            Anchor = point;
            Right = right;
            Weight = weight;
        }

        internal void Apply(GroundContact contact, Vector3 position)
        {
            if (!selected) return;
            if (pole)
                contact.PreparePole(selected.ClosestPoint(position + Vector3.up * 1.49f), useRight, Weight);
            else contact.PrepareCrossbar(Anchor, Right, Weight);
        }
    }
}
