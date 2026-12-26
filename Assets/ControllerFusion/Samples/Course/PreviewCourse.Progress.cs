using UnityEngine;

namespace ControllerFusion.Samples
{
    // Read-only projection for telemetry. Negative metres on a span mean distance before its feed bar.
    public readonly struct CircuitProgress
    {
        public const int Approach = -3, FirstArc = -2, SecondArc = -1;
        public readonly int Stage;
        public readonly float Metres, ArcLength;
        public readonly bool AtGoal;

        internal CircuitProgress(int stage, float metres, float arcLength = 0, bool atGoal = false)
        {
            Stage = stage;
            Metres = metres;
            ArcLength = arcLength;
            AtGoal = atGoal;
        }
    }

    public sealed partial class PreviewCourse
    {
        public bool TryGetProgress(Vector3 world, out CircuitProgress progress)
        {
            progress = default;
            if (!circuit || !circuitRoot) return false;
            Vector3 local = world - circuitRoot.transform.position;
            if (!inSpire && local.z < CliffBar)
            {
                progress = new CircuitProgress(CircuitProgress.Approach, local.z);
                return true;
            }
            if (inSpire && spireIndex >= SpireWalls)
            {
                progress = new CircuitProgress(SpireWalls, local.z, atGoal: true);
                return true;
            }

            int stage;
            ArcPath arc;
            if (inSpire)
            {
                stage = spireIndex;
                var span = spans[stage];
                float ahead = Vector3.Dot(span.Feed - local, Heading(span.Approach));
                if (ahead > 0)
                {
                    progress = new CircuitProgress(stage, -ahead);
                    return true;
                }
                arc = span.Arc;
            }
            else
            {
                bool second = OnSecondArc(local);
                stage = second ? CircuitProgress.SecondArc : CircuitProgress.FirstArc;
                arc = second ? outsideArc : insideArc;
            }
            float length = arc.Radius * arc.Degrees * Mathf.Deg2Rad;
            progress = new CircuitProgress(stage, arc.Progress(local) * length, length);
            return true;
        }
    }
}
