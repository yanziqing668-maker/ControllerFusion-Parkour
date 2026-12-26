using UnityEngine;

namespace ControllerFusion.Samples
{
    // Award a link only after its required action and a grounded recovery on the far side.
    internal sealed class ChainRun
    {
        private static readonly float[] Entry = { 14, 36, 56, 72, 84 };
        private static readonly float[] Exit = { 21, 43, 65, 76, 100 };
        private static readonly float[] Limit = { 31, 53, 72, 82, 107 };
        private static readonly string[] Cue = { "Sill / Space", "Window / Space", "Gap / Space",
            "Vault / hold sprint", "Roll / hold sprint", "Finish / green" };
        private readonly ChallengeRun run = new ChallengeRun(5);
        private bool seen;
        private string failed;
        private double stopped, best;

        internal void Restart()
        {
            run.TryRestart(Time.timeAsDouble);
            failed = null;
            seen = false;
        }

        internal string Status
        {
            get
            {
                string label = failed ?? (run.Phase == ChallengeRunPhase.Finished ? "Finish / M retry" : Cue[run.LastCheckpoint]);
                double seconds = run.GetElapsedSeconds(failed == null ? Time.timeAsDouble : stopped);
                return $"{run.LastCheckpoint}/5    {seconds:F2}s    {label}" + (best > 0 ? $"    Best {best:F2}s" : "");
            }
        }

        internal void Tick(Vector3 position, MotionPose pose)
        {
            if (failed != null || run.Phase == ChallengeRunPhase.Finished) return;
            double now = Time.timeAsDouble;
            float z = position.z;
            if (run.Phase == ChallengeRunPhase.Ready && z >= 1) run.TryStart(now);
            if (run.Phase != ChallengeRunPhase.Running) return;
            stopped = now;
            if (Mathf.Abs(position.x - 640) > 4 || position.y < (z < 80 ? 5.5f : -.5f))
            {
                failed = "Off course / M retry";
                return;
            }
            int index = run.LastCheckpoint;
            bool grounded = pose == MotionPose.Sprinting || pose == MotionPose.Running;
            if (index == 5)
            {
                if (z >= 108 && grounded && run.TryFinish(now))
                {
                    double result = run.GetElapsedSeconds(now);
                    if (best == 0 || result < best) best = result;
                }
                return;
            }
            // A jump from the lip at 82 m lands around 95 m instead of 93 m.
            // A stationary landing ends this attempt, not control of the player.
            if (index == 4 && !seen && pose == MotionPose.HardLanding && z >= Entry[index])
            {
                failed = "No roll / hold forward on landing / M retry";
                return;
            }
            if (z > Limit[index])
            {
                failed = $"Missed link {index + 1} / M retry";
                return;
            }
            var required = index < 3 ? MotionPose.Jumping : index == 3 ? MotionPose.Vault : MotionPose.Rolling;
            if (z >= Entry[index] && z < Exit[index] && pose == required) seen = true;
            if (seen && grounded && z >= Exit[index] && run.TryPassCheckpoint(index + 1, now)) seen = false;
        }
    }
}
