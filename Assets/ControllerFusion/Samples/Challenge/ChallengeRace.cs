using System;

namespace ControllerFusion.Samples
{
    public enum OpponentState { Missing, Waiting, Visible, Expired }

    public sealed partial class ChallengeRace
    {
        private readonly ChallengeTrial trial;
        private readonly string id;
        private readonly int revision;
        private readonly ChallengeGate[] gates;
        // B05 discards slower recordings. An unseeded trial retains the current lap only.
        private ChallengeTrial lap;
        private ChallengeGhost opponent;
        private double wall, active, lastX, lastY, lastZ;
        private bool positioned;

        public ChallengeRunPhase Phase => trial.Phase;
        public double Seconds => trial.ElapsedSeconds;
        public ChallengeRecord Best => trial.Best;
        public ChallengeGhost BestGhost => trial.BestGhost;
        public ChallengeRecord Result => trial.LastResult;
        public bool Paused { get; private set; }
        public int Restarts { get; private set; }

        public ChallengeRace(string id, int revision, ChallengeGate[] gates,
            ChallengeRecord best = null, ChallengeGhost ghost = null)
        {
            trial = new ChallengeTrial(id, revision, gates, best, ghost);
            this.id = id;
            this.revision = revision;
            this.gates = (ChallengeGate[])gates.Clone();
            Prepare();
        }

        private void Prepare()
        {
            opponent = BestGhost;
            lap = Best == null ? trial : new ChallengeTrial(id, revision, gates);
            positioned = Paused = false;
            active = 0;
        }

        private static bool Valid(double now, double x, double y, double z, double yaw) =>
            double.IsFinite(now) && double.IsFinite(x) && double.IsFinite(y) &&
            double.IsFinite(z) && double.IsFinite(yaw);

        public bool Restart(double now, double x, double y, double z, double yaw)
        {
            if (!Valid(now, x, y, z, yaw) || (positioned && now < wall)) return false;
            trial.Reset();
            Prepare();
            Restarts++;
            Sample(now, x, y, z, yaw);
            return true;
        }

        // Pause at the latest accepted physics sample.
        public bool Pause()
        {
            if (!positioned || Paused || Phase == ChallengeRunPhase.Finished) return false;
            return Paused = true;
        }

        public bool Resume(double now, double x, double y, double z, double yaw)
        {
            if (!Paused || !Valid(now, x, y, z, yaw) || now < wall) return false;
            if (x != lastX || y != lastY || z != lastZ)
                return Restart(now, x, y, z, yaw);
            wall = now;
            Paused = false;
            return true;
        }

        public int Sample(double now, double x, double y, double z, double yaw)
        {
            if (Paused || Phase == ChallengeRunPhase.Finished || !Valid(now, x, y, z, yaw))
                return 0;
            double next = positioned ? active + (now - wall) : 0;
            if (positioned && (next <= active || !double.IsFinite(next))) return 0;
            positioned = true;
            wall = now;
            active = next;
            lastX = x;
            lastY = y;
            lastZ = z;
            int count = trial.Sample(x, y, z, yaw, active);
            if (lap != trial) lap.Sample(x, y, z, yaw, active);
            if (count > 0) Notify(count);
            return count;
        }

        public OpponentState Opponent(out ChallengeGhost.Pose pose)
        {
            pose = default;
            if (opponent == null) return OpponentState.Missing;
            if (Phase == ChallengeRunPhase.Ready) return OpponentState.Waiting;
            if (Seconds > opponent.TotalSeconds) return OpponentState.Expired;
            pose = opponent.Sample(Seconds);
            return OpponentState.Visible;
        }

        public ChallengeReplay CreateReplay() =>
            Result == null || lap.BestGhost == null ? null : new ChallengeReplay(lap.BestGhost);
    }

    public sealed class ChallengeReplay
    {
        private readonly ChallengeGhost ghost;
        internal ChallengeReplay(ChallengeGhost ghost) => this.ghost = ghost;
        public double Seconds { get; private set; }
        public double Duration => ghost.TotalSeconds;
        public bool Playing { get; private set; }
        public ChallengeGhost.Pose Pose => ghost.Sample(Seconds);
        public void Pause() => Playing = false;
        public void Play()
        {
            if (Seconds == Duration) Seconds = 0;
            Playing = true;
        }

        public void Seek(double seconds)
        {
            if (!double.IsFinite(seconds)) return;
            Seconds = Math.Max(0, Math.Min(seconds, Duration));
            if (Seconds == Duration) Pause();
        }

        public void Advance(double delta, double speed = 1)
        {
            if (Playing && double.IsFinite(delta) && double.IsFinite(speed) && delta > 0 && speed > 0)
                Seek(Math.Min(Duration, Seconds + delta * speed));
        }
    }
}
