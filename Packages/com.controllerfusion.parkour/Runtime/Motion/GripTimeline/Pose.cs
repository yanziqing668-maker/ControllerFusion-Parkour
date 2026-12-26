using System;

namespace GripTimeline
{
    // Weights are normalized. Phases are unwrapped radians, gated by Load/Residual.
    public readonly struct Pose
    {
        public readonly double Load, Tuck, Extension, Release, Residual;
        public readonly double LeftLeg, RightLeg, Shoulder, Hip;

        private Pose(double load, double tuck, double extension, double release, double residual,
                     double leftLeg, double rightLeg, double shoulder, double hip)
        {
            Load = load;
            Tuck = tuck;
            Extension = extension;
            Release = release;
            Residual = residual;
            LeftLeg = leftLeg;
            RightLeg = rightLeg;
            Shoulder = shoulder;
            Hip = hip;
        }

        internal static double Smooth(double x)
        {
            x = Math.Clamp(x, 0, 1);
            return x * x * (3 - 2 * x);
        }

        internal static Pose Attached(double phase, Bar bar, int side, double age, double drive)
        {
            bool vertical = bar == Bar.Vertical;
            double load = Smooth(age / (vertical ? .14 : .115));
            double gather = .5 + .5 * Math.Cos(phase * (vertical ? 1 : 2));
            double offset = side * (vertical ? .18 : .08);
            return new Pose(load, load * gather * (1 - drive), drive, 0, 0,
                phase - offset, phase + offset, phase + .16, phase - .07);
        }

        internal Pose Tail(double age)
        {
            double fade = 1 - Smooth(age / Timeline.TailSeconds);
            double advance = 1 - fade;
            return new Pose(Load * (1 - Smooth(age / .11)), Tuck * fade, Extension * fade,
                1 - Smooth(age / .09), fade, LeftLeg + advance, RightLeg + advance,
                Shoulder + advance, Hip + advance);
        }

        private static double Mix(double a, double b, double t) => a + (b - a) * t;

        internal static Pose Interpolate(in Pose a, in Pose b, double alpha)
        {
            if (!(alpha > 0)) return a;
            if (alpha >= 1) return b;
            return new Pose(Mix(a.Load, b.Load, alpha), Mix(a.Tuck, b.Tuck, alpha),
                Mix(a.Extension, b.Extension, alpha), Mix(a.Release, b.Release, alpha),
                Mix(a.Residual, b.Residual, alpha), Mix(a.LeftLeg, b.LeftLeg, alpha),
                Mix(a.RightLeg, b.RightLeg, alpha), Mix(a.Shoulder, b.Shoulder, alpha),
                Mix(a.Hip, b.Hip, alpha));
        }
    }
}
