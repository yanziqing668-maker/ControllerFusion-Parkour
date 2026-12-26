using System;

namespace ControllerFusion.RouteCore
{
    public struct StyleLimits
    {
        public float MinSpeed, MaxSpeed, MaxAngle, MinHead, WindowHead, SideSpace;
        public float WallNear, WallFar, MinHeight, MaxHeight, MaxThickness, MinFaceDot;
        public float GapNear, GapFar, MinGap;
        public float LevelSeconds, Gravity, MaxRise, MaxDrop, BeforeSeconds, AfterSeconds;
        public float EdgeReserve, MaxSampleSeconds;

        public static StyleLimits Default => new StyleLimits
        {
            MinSpeed = 7.2f, MaxSpeed = 10, MaxAngle = 23.07392f, MinHead = 2.8f,
            WindowHead = 3.8f, SideSpace = .73f, WallNear = 2.25f, WallFar = 4.65f,
            MinHeight = .45f, MaxHeight = .96f, MaxThickness = .95f, MinFaceDot = .87f,
            GapNear = .4f, GapFar = 4.65f, MinGap = .5f, LevelSeconds = .78f,
            Gravity = 20, MaxRise = .32f, MaxDrop = .32f, BeforeSeconds = .22f,
            AfterSeconds = .12f, EdgeReserve = .8f, MaxSampleSeconds = .1f
        };

        private static bool Range(float lo, float hi) => lo > 0 && lo <= hi && float.IsFinite(hi);

        public bool Valid => Range(MinSpeed, MaxSpeed) && MaxAngle >= 0 && MaxAngle < 90 &&
            Range(MinHead, WindowHead) && Range(SideSpace, SideSpace) &&
            Range(WallNear, WallFar) && Range(MinHeight, MaxHeight) && Range(.1f, MaxThickness) &&
            MinFaceDot > 0 && MinFaceDot <= 1 && Range(GapNear, GapFar) && Range(MinGap, MinGap) &&
            Range(LevelSeconds, LevelSeconds) && Range(Gravity, Gravity) &&
            MaxRise >= 0 && float.IsFinite(MaxRise) && MaxDrop >= 0 && float.IsFinite(MaxDrop) &&
            Range(BeforeSeconds, LevelSeconds) && Range(AfterSeconds, LevelSeconds) &&
            Range(EdgeReserve, EdgeReserve) && Range(MaxSampleSeconds, MaxSampleSeconds);
    }

    public readonly struct TakeoffWindow
    {
        public readonly float Seconds, Travel, Near, Far, Reserve, Margin;
        public bool Fits => Seconds > 0 && Margin >= 0;

        private TakeoffWindow(float seconds, float travel, float near, float far, float reserve, float margin)
        {
            Seconds = seconds;
            Travel = travel;
            Near = near;
            Far = far;
            Reserve = reserve;
            Margin = margin;
        }

        // Descending root of h = g*t*(levelSeconds-t)/2.
        public static bool TryPredict(float speed, float cap, float height, in StyleLimits p,
            out float seconds, out float travel)
        {
            seconds = travel = 0;
            if (!p.Valid || !(speed > 0 && speed <= p.MaxSpeed && cap > 0 && float.IsFinite(cap) &&
                height >= -p.MaxDrop && height <= p.MaxRise)) return false;
            double half = p.LevelSeconds * .5;
            double square = half * half - 2.0 * height / p.Gravity;
            if (square <= 0) return false;
            seconds = (float)(half + Math.Sqrt(square));
            travel = Math.Min(speed, cap) * seconds;
            return travel > 0 && float.IsFinite(travel);
        }

        // Near/Far bound distance to the leading edge. LandingMargin is the
        // supported radius around SampleDistance, independent of the prediction.
        public static Reason Measure(in Takeoff s, in StyleLimits p, out TakeoffWindow window)
        {
            window = default;
            if (!p.Valid) return Reason.InvalidLimits;
            bool wall = s.Feature == Feature.Wall;
            if ((!wall && s.Feature != Feature.Gap) || !AirChoice.Known(s.Speed) ||
                !AirChoice.Known(s.JumpLimit) || !AirChoice.Known(s.LandingHeight) ||
                !AirChoice.Known(s.Distance) || s.Distance <= 0 ||
                !AirChoice.Known(s.Thickness) || s.Thickness <= 0 ||
                !AirChoice.Known(s.SampleDistance) || s.SampleDistance <= 0 ||
                !AirChoice.Known(s.LandingMargin) || s.LandingMargin <= 0 ||
                !AirChoice.Known(s.Uncertainty) || s.Uncertainty < 0 ||
                !AirChoice.Known(s.SampleSeconds) || s.SampleSeconds < 0) return Reason.Unknown;
            if (s.SampleSeconds > p.MaxSampleSeconds) return Reason.Stale;
            if (s.Speed < p.MinSpeed) return Reason.Jog;
            if (!TryPredict(s.Speed.Value, s.JumpLimit.Value, s.LandingHeight.Value, p,
                out float seconds, out float travel)) return Reason.OutOfModel;

            float v = Math.Min(s.Speed.Value, s.JumpLimit.Value);
            float reserve = s.Uncertainty.Value + v * s.SampleSeconds.Value;
            // For a gap the body can still unfold over the opening.
            float near = (wall ? Math.Max(p.WallNear, v * p.BeforeSeconds) : p.GapNear) + reserve;
            float far = Math.Min(wall ? p.WallFar : p.GapFar,
                travel - s.Thickness.Value - Math.Max(p.EdgeReserve, v * p.AfterSeconds)) - reserve;
            float support = s.LandingMargin.Value - Math.Abs(travel - s.SampleDistance.Value) - reserve;
            float timing = Math.Min(s.Distance.Value - near, far - s.Distance.Value);
            float unfold = v * (seconds - p.BeforeSeconds - p.AfterSeconds) - 2 * reserve;
            float margin = Math.Min(unfold, Math.Min(support, timing));
            if (!float.IsFinite(margin)) return Reason.OutOfModel;
            window = new TakeoffWindow(seconds, travel, near, far, reserve, margin);
            if (support < 0) return Reason.NoRunout;
            if (unfold < 0 || far < near) return Reason.TooShort;
            return timing < 0 ? Reason.OutsideWindow : Reason.Fits;
        }
    }
}
