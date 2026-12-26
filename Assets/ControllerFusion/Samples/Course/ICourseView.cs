using UnityEngine;

namespace ControllerFusion.Samples
{
    // The course reports path geometry. The view owns camera response and effect lifetime.
    public enum ArcSection { Ribbon, Spire, Weave }

    public readonly struct ArcSample
    {
        public readonly ArcSection Section;
        public readonly float Approach, Tangent, Exit, Along, Progress;
        public readonly bool Outer, Running;

        public ArcSample(ArcSection section, float approach, float tangent, float exit,
            float along, float progress, bool outer, bool running)
        {
            Section = section;
            Approach = approach;
            Tangent = tangent;
            Exit = exit;
            Along = along;
            Progress = progress;
            Outer = outer;
            Running = running;
        }
    }

    public readonly struct SteeringSettings
    {
        public readonly float TurnRate, RibbonExit, SpireExit, WeaveExit;

        public SteeringSettings(float turnRate, float ribbonExit, float spireExit, float weaveExit)
        {
            TurnRate = Limit(turnRate, 60, 210, 135);
            RibbonExit = Limit(ribbonExit, .6f, .95f, .74f);
            SpireExit = Limit(spireExit, .6f, .95f, .70f);
            WeaveExit = Limit(weaveExit, .8f, .99f, .91f);
        }

        public static SteeringSettings Default => new SteeringSettings(135, .74f, .70f, .91f);

        private static float Limit(float value, float min, float max, float fallback) =>
            float.IsFinite(value) ? Mathf.Clamp(value, min, max) : fallback;
    }

    public interface ICourseView : System.IDisposable
    {
        void Align(float? pitch = null);
        bool Turn(float delta);
        void Begin(GameObject root, Material surfaces, Renderer[] beams, SteeringSettings steering, float heading);
        void SetRunner(Vector3 position);
        void Follow(float heading);
        void Follow(in ArcSample arc);
    }
}
