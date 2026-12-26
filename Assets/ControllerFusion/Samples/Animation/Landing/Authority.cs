#nullable enable
using System;

namespace ControllerFusion.LandingMatrix
{
    public enum Landing { Unknown, Light, Hard, Roll }
    public enum Branch { Unknown, PoleStep = 1, PoleRoll, Runout, Shallow, Hard, MovingRoll }

    // Snapshot before ChangeState. Preserve Unity's vector comparisons and PlanarSpeed rounding.
    public struct Contact
    {
        public float? Drop, HardDistance, PlanarSpeed, VerticalSpeed, ForwardInput;
        public bool? PoleFlight, RunoutActive, SprintHeld, Moving, ShouldWalk, ShouldSprint;
        public float? WallAlignment, TangentSpeed;
    }

    public static class Authority
    {
        internal static bool Known(float? value) => value.HasValue && float.IsFinite(value.Value);

        public static (Landing State, Branch Rule) Predict(in Contact c)
        {
            if (!Known(c.Drop) || !c.PoleFlight.HasValue) return default;
            if (c.PoleFlight.Value && c.Drop > .4f && c.Drop < 4f)
            {
                if (!Known(c.PlanarSpeed) || c.PlanarSpeed < 0 || !Known(c.VerticalSpeed)) return default;
                if (c.PlanarSpeed > 6 && c.VerticalSpeed < -2)
                {
                    if (!Known(c.ForwardInput) || !c.SprintHeld.HasValue) return default;
                    return c.ForwardInput > .5f && !c.SprintHeld.Value
                        ? (Landing.Light, Branch.PoleStep) : (Landing.Roll, Branch.PoleRoll);
                }
            }
            if (!Known(c.HardDistance) || c.HardDistance < 0) return default;
            if (c.Drop < c.HardDistance)
            {
                if (c.Drop >= .35f)
                {
                    if (!c.RunoutActive.HasValue) return default;
                    if (c.RunoutActive.Value)
                    {
                        if (!c.SprintHeld.HasValue || !Known(c.WallAlignment) || !Known(c.TangentSpeed))
                            return default;
                        if (c.SprintHeld.Value && c.WallAlignment > .7f && c.TangentSpeed >= 5)
                            return (Landing.Roll, Branch.Runout);
                    }
                }
                return (Landing.Light, Branch.Shallow);
            }
            if (!c.Moving.HasValue || !c.ShouldWalk.HasValue || !c.ShouldSprint.HasValue) return default;
            return !c.Moving.Value || c.ShouldWalk.Value && !c.ShouldSprint.Value
                ? (Landing.Hard, Branch.Hard) : (Landing.Roll, Branch.MovingRoll);
        }
    }
}

