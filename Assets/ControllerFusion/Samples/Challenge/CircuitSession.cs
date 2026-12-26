using System;
using System.Collections.Generic;

namespace ControllerFusion.Samples
{
    public enum CircuitMode { Full, AirRelay, Summit, Spire, Weave }

    // Distances are metres in course space. The finish speed is measured in m/s.
    public readonly struct CircuitRules
    {
        public readonly float StartDistance, Drop, SpireDrop, FinishHeight, FinishSpeed;

        public CircuitRules(float startDistance, float drop, float spireDrop, float finishHeight, float finishSpeed)
        {
            StartDistance = Limit(startDistance, .05f, 2f, .2f);
            Drop = Limit(drop, 1f, 15f, 4f);
            SpireDrop = Limit(spireDrop, 1f, 15f, 6f);
            FinishHeight = Limit(finishHeight, .05f, .5f, .2f);
            FinishSpeed = Limit(finishSpeed, .1f, 3f, 1f);
        }

        public static CircuitRules Default => new CircuitRules(.2f, 4f, 6f, .2f, 1f);

        static float Limit(float value, float min, float max, float fallback) =>
            float.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;

        public bool HasFallen(float height, bool inSpire, float floor) =>
            height < (inSpire ? floor - SpireDrop : -Drop);

        public bool CanFinish(float verticalOffset, float verticalSpeed) =>
            Math.Abs(verticalOffset) < FinishHeight && Math.Abs(verticalSpeed) < FinishSpeed;
    }

    // The scene supplies geometry and time. This session owns attempts and per-route records.
    public sealed class CircuitSession
    {
        readonly Dictionary<CircuitMode, ChallengeSession> races = new Dictionary<CircuitMode, ChallengeSession>();
        ChallengeSession current;
        public CircuitMode Mode { get; private set; }
        public CircuitRules Rules { get; private set; }
        public SprintStatus Status { get; private set; } = SprintStatus.Exited;
        public double? BestSeconds => current?.Best?.TotalSeconds;
        public bool Ended => Status == SprintStatus.Failed || Status == SprintStatus.Finished;

        public void Restart(CircuitMode mode, CircuitRules rules, double now)
        {
            if (!double.IsFinite(now)) throw new ArgumentOutOfRangeException(nameof(now));
            if (rules.StartDistance == 0) rules = CircuitRules.Default;
            // A live edit starts a new set of comparable records on the next restart.
            if (!rules.Equals(Rules)) races.Clear();
            Rules = rules;
            Mode = mode;
            if (!races.TryGetValue(mode, out current) ||
                (current.Phase != ChallengeRunPhase.Ready && !current.TryRestart(now)))
                races[mode] = current = new ChallengeSession(mode.ToString(), 1, 0);
            Status = SprintStatus.Ready;
        }

        public bool TryStart(double now, float position, float origin = 0f)
        {
            // Mono can retain extra precision in a sum. Round the line to the same float grid as the position.
            float startLine = (float)(origin + Rules.StartDistance);
            if (Status != SprintStatus.Ready || !float.IsFinite(position) || !float.IsFinite(origin) ||
                position < startLine || !current.TryStart(now)) return false;
            Status = SprintStatus.Running;
            return true;
        }

        public bool TryFinish(double now)
        {
            if (Status != SprintStatus.Running || !current.TryFinish(now)) return false;
            Status = SprintStatus.Finished;
            return true;
        }

        public bool TryFail()
        {
            if (Status != SprintStatus.Running) return false;
            Status = SprintStatus.Failed;
            return true;
        }

        public float Elapsed(double now) => Status == SprintStatus.Running || Status == SprintStatus.Finished
            ? (float)current.GetElapsedSeconds(now) : 0f;

        public void Exit()
        {
            current = null;
            Status = SprintStatus.Exited;
        }
    }
}
