using ControllerFusion.WarpCore;
using System.Numerics;

namespace ControllerFusion
{
    // A unit vertical correction with zero residual before MatchTarget settles.
    // Reuse the shape for all heights. The state still sweeps every proposed step.
    internal static class VaultLift
    {
        private static readonly Trajectory Track = new Trajectory(default, new[]
        {
            new Key(0, default), new Key(1, new Pose(Vector3.UnitZ, 0))
        });
        private static readonly Plan Shape = new Plan(Track,
            new Target(1, new Vector3(0,1,.37f), -Vector3.UnitZ, new Pose(Vector3.UnitZ,0)),
            default, Phase.Support, new[]
            {
                new Window(.10f, Axis.Y, 1, 0), new Window(.37f, Axis.Y, 1, 0),
                new Window(.59f, Axis.Y, 1, 0), new Window(1, Axis.Y, 1, 0)
            });

        public static float Weight(float time)
        {
            if (!(time > 0 && time < .81f)) return 0;
            float phase = time <= .37f ? time : .37f + (time - .37f) * (.63f / .44f);
            return Shape.Sample(System.Math.Min(1f, phase)).Position.Y;
        }
    }
}
