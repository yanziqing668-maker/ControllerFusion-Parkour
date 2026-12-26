using System;

namespace ControllerFusion.Samples
{
    public enum SprintStatus { Ready, Running, Paused, Failed, Finished, Exited }

    public readonly struct SprintHud
    {
        public readonly SprintStatus Status;
        public readonly int NextGate;
        public readonly double Seconds;
        public readonly string Reason;
        public readonly ChallengeSplit? Split;
        public readonly double? BestSeconds, SegmentDelta;
        public readonly SprintResult Result;
        internal SprintHud(SprintStatus status, ChallengeTrial trial, string reason, SprintTrial owner)
        {
            Status = status; NextGate = trial.NextGateIndex; Seconds = trial.ElapsedSeconds;
            Reason = reason; Split = trial.LatestSplit;
            BestSeconds = owner.Best?.Record.TotalSeconds;
            SegmentDelta = owner.SegmentDelta; Result = owner.Result;
        }
    }

    public sealed partial class SprintTrial
    {
        private readonly SprintTrialRoute route;
        private ChallengeTrial trial;
        private SprintStatus status, beforePause;
        private SprintFrame last;
        private bool positioned, evidence, resumed;
        private readonly SprintEvent[] events = new SprintEvent[4];
        private bool hasYaw;
        private double clock, furthest;
        private string reason;

        public SprintHud Hud => new SprintHud(status, trial, reason, this);
        public SprintTrial(SprintTrialRoute route, SprintBest best = null)
        {
            this.route = route ?? throw new ArgumentNullException(nameof(route));
            Best = best;
            Restart();
        }

        public void Restart()
        {
            comparison = Best?.Record; Result = SprintResult.Incomplete;
            trial = new ChallengeTrial(route.Id, route.Revision, route.Gates, comparison, Best?.Ghost);
            positioned = evidence = resumed = false;
            hasYaw = true;
            clock = 0; reason = null; status = SprintStatus.Ready;
        }

        public void Pause()
        {
            if (status != SprintStatus.Ready && status != SprintStatus.Running) return;
            beforePause = status; status = SprintStatus.Paused;
        }

        public void Resume()
        {
            if (status != SprintStatus.Paused) return;
            status = beforePause; resumed = positioned;
        }

        public void Exit() => status = SprintStatus.Exited;
        private void Fail(string message) { reason = message; status = SprintStatus.Failed; }

        public void Sample(in SprintFrame f)
        {
            if (status != SprintStatus.Ready && status != SprintStatus.Running) return;
            if (!double.IsFinite(f.Time) || !double.IsFinite(f.Yaw ?? 0) ||
                !double.IsFinite(f.X) || !double.IsFinite(f.Y) || !double.IsFinite(f.Z))
            { Fail("Nonfinite frame"); return; }
            if (Math.Abs(f.X) > route.HalfWidth) { Fail("Outside corridor"); return; }
            if (!positioned)
            {
                if (f.Z >= route.Start) { Fail("Missing approach"); return; }
                furthest = f.Z;
            }
            else
            {
                double dt = f.Time - last.Time;
                double dx = f.X - last.X, dy = f.Y - last.Y, dz = f.Z - last.Z;
                double distance = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                if (!(dt > 0 && double.IsFinite(dt))) { Fail("Invalid time"); return; }
                if (resumed)
                {
                    if (distance != 0 || f.Action != last.Action || f.Yaw != last.Yaw)
                        Fail("Moved while paused");
                    resumed = false; last = f; return;
                }
                if (dt > .100001) { Fail("Sampling gap"); return; }
                if (distance > Math.Min(1, 25 * dt + .03)) { Fail("Teleport"); return; }
                double tolerance = trial.NextGateIndex == 1 && evidence && f.Action == SprintAction.Vault ? .25 : .2;
                if (f.Z < furthest - tolerance) { Fail("Reverse"); return; }
                furthest = Math.Max(f.Z, furthest);
                clock += dt;
            }

            int gate = trial.NextGateIndex;
            if (gate >= 1 && gate <= 4)
            {
                var zone = route.Zones[gate - 1];
                if (f.Z >= zone.Begin && f.Z <= zone.EvidenceEnd && f.Action == zone.Action && f.Z > last.Z)
                {
                    if (!evidence) events[gate - 1] = new SprintEvent(f.Action, trial.ElapsedSeconds + (f.Time - last.Time));
                    evidence = true;
                }
                if (!evidence && f.Z > zone.EvidenceEnd) { Fail("Missing " + zone.Action); return; }
                bool sliding = zone.Action == SprintAction.Slide && f.Action == SprintAction.Slide;
                if (zone.Action == SprintAction.Slide && f.Z >= zone.EvidenceEnd && !sliding &&
                    (f.Z < zone.Exit || last.Action != SprintAction.Slide))
                { Fail("Slide interrupted"); return; }
                if (f.Z >= zone.Exit && (Math.Abs(f.Y - zone.Floor) > .5 ||
                    (f.Action != SprintAction.Move && !sliding)))
                { Fail("Unsafe exit " + zone.Action); return; }
            }
            if (gate == 5 && f.Z >= route.Finish && f.Action != SprintAction.Move)
            { Fail("Unsafe finish"); return; }
            if (trial.ElapsedSeconds >= ChallengeGhost.MaxSeconds - .1) { Fail("Timeout"); return; }
            hasYaw &= f.Yaw.HasValue;
            int passed = trial.Sample(f.X, f.Y, f.Z, f.Yaw ?? 0, clock);
            if (passed > 1) { Fail("Multiple gates"); return; }
            double target = gate == 0 ? route.Start : gate == 5 ? route.Finish : route.Zones[gate - 1].Exit;
            if (passed == 0 && f.Z >= target) { Fail("Missed gate height"); return; }
            if (passed == 1) evidence = false;
            last = f; positioned = true;
            if (trial.Phase == ChallengeRunPhase.Running) status = SprintStatus.Running;
            if (trial.Phase == ChallengeRunPhase.Finished) Complete();
        }
    }
}
