#nullable enable
using System;

namespace ControllerFusion.JumpMatrix
{
    public enum Source { Unknown, Ground, WallLeft, WallRight, Kick, Swing, Pole }
    public enum Direction { Unknown, Neutral, Forward, Left, Right, Back }
    public enum Style { Unknown, Plain, Front, Side, Exit }
    public enum Pose { KeepExisting, FrontAir, Layout, SideAir, SideTwist, ExitLeft, ExitRight }
    public static class Keys
    {
        public const string Front = "FrontAir", Layout = "Layout", Side = "SideAir", Twist = "SideTwist",
            Left = "ExitLeft", Right = "ExitRight";

        internal static Pose Parse(string key) => key switch
        {
            Front => Pose.FrontAir, Layout => Pose.Layout, Side => Pose.SideAir,
            Twist => Pose.SideTwist, Left => Pose.ExitLeft, Right => Pose.ExitRight,
            _ => throw new ArgumentException("Unknown jump key: " + key)
        };
    }

    public struct Entry
    {
        public Source Source;
        public Direction Input;
        public float? Vx, Vz, AvailableSeconds;
        public bool? ManualFront, ManualSide;
        public Style Approved;

        // Input transformed into the chosen local frame. Diagonal ties go longitudinal.
        public static Direction Relative(float? right, float? forward, float deadZone)
        {
            if (!Known(right) || !Known(forward) || !float.IsFinite(deadZone) || deadZone < 0)
                return Direction.Unknown;
            float x = right!.Value, z = forward!.Value;
            if (Math.Sqrt((double)x * x + (double)z * z) <= deadZone) return Direction.Neutral;
            if (Math.Abs(x) > Math.Abs(z)) return x > 0 ? Direction.Right : Direction.Left;
            return z > 0 ? Direction.Forward : Direction.Back;
        }

        internal static bool Known(float? value) => value.HasValue && float.IsFinite(value.Value);
    }

    public struct Candidate
    {
        public int Rule;
        public string Key;
        public Source Source;
        public Direction Input;
        public float Min, Max;
        public float? Seconds;
        public bool Bound;
    }

    internal readonly struct Row
    {
        public readonly int Rule;
        public readonly Pose Pose;
        public readonly Style Style;
        public readonly Direction Input;
        public readonly Source Source;
        public readonly float Min, Max;
        public readonly float? Seconds;
        public readonly bool Bound;

        public Row(Candidate c)
        {
            Rule = c.Rule;
            Pose = Keys.Parse(c.Key);
            Style = Pose switch
            {
                Pose.FrontAir or Pose.Layout => Style.Front,
                Pose.SideAir or Pose.SideTwist => Style.Side,
                _ => Style.Exit
            };
            Source = c.Source;
            Input = c.Input;
            Min = c.Min;
            Max = c.Max;
            Seconds = c.Seconds;
            Bound = c.Bound;
            if (Rule <= 0 || Source < Source.Ground || Source > Source.Pole ||
                Input < Direction.Neutral || Input > Direction.Back ||
                !float.IsFinite(Min) || !float.IsFinite(Max) || Min < 0 || Max <= Min ||
                (Seconds.HasValue && (!float.IsFinite(Seconds.Value) || Seconds <= 0)) ||
                (Style == Style.Exit && Source != (Pose == Pose.ExitLeft ? Source.WallLeft : Source.WallRight)))
                throw new ArgumentException("Invalid jump rule " + Rule);
        }
    }
}
