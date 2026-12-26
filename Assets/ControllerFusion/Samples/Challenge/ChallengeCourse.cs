using System;

namespace ControllerFusion.Samples
{
    public sealed class ChallengeCourse
    {
        private readonly ChallengeGate[] gates;
        private readonly ChallengeSession session;
        private bool positioned;
        private double lastX, lastY, lastZ, lastSeconds, startedAt;

        internal double StartedAt => startedAt;
        internal double StartFraction { get; private set; }
        internal double FinishFraction { get; private set; }
        public int NextGateIndex { get; private set; }
        public int PassedCount => NextGateIndex;
        public ChallengeSplit? LatestSplit =>
            session.TryGetLatestSplit(out var split) ? split : (ChallengeSplit?)null;

        public ChallengeCourse(ChallengeGate[] gates, ChallengeSession session)
        {
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            if (session.Phase != ChallengeRunPhase.Ready)
                throw new ArgumentException("Session must be ready.", nameof(session));
            if (gates == null)
                throw new ArgumentNullException(nameof(gates));
            if (gates.Length < 2 || gates.Length - 2 >= ChallengeRecord.MaxPoints ||
                (session.Best != null && session.Best.CheckpointCount != gates.Length - 2))
                throw new ArgumentException("Invalid gate count.", nameof(gates));
            foreach (var gate in gates)
                if (!gate.IsValid)
                    throw new ArgumentException("Uninitialized gate.", nameof(gates));
            this.gates = (ChallengeGate[])gates.Clone();
        }

        public void Reset()
        {
            if (session.Phase != ChallengeRunPhase.Ready)
                session.TryRestart(lastSeconds);
            positioned = false;
            NextGateIndex = 0;
            StartFraction = FinishFraction = 0;
        }

        // Returns the number of gates accepted on this segment.
        public int Sample(double x, double y, double z, double seconds)
        {
            if (!double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(z) ||
                !double.IsFinite(seconds) || (positioned && (seconds < lastSeconds ||
                !double.IsFinite(seconds - lastSeconds))) ||
                (session.Phase == ChallengeRunPhase.Running && !double.IsFinite(seconds - startedAt)))
                return 0;

            int before = NextGateIndex;
            double previous = 0;
            while (positioned && NextGateIndex < gates.Length)
            {
                int index = NextGateIndex;
                if (!gates[index].TryCross(lastX, lastY, lastZ, x, y, z, out double t) || t < previous)
                    break;

                double time = Math.Min(seconds, lastSeconds + (seconds - lastSeconds) * t);
                bool accepted = index == 0 ? session.TryStart(time)
                    : index == gates.Length - 1 ? session.TryFinish(time)
                    : session.TryPassCheckpoint(index, time);
                if (!accepted)
                    break;
                if (index == 0)
                {
                    startedAt = time;
                    StartFraction = t;
                }
                else if (index == gates.Length - 1)
                    FinishFraction = t;
                previous = t;
                NextGateIndex++;
            }

            positioned = true;
            lastX = x;
            lastY = y;
            lastZ = z;
            lastSeconds = seconds;
            return NextGateIndex - before;
        }
    }
}
