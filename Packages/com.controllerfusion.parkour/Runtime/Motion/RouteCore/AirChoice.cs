using System;
using ControllerFusion.FlowCore;

namespace ControllerFusion.RouteCore
{
    public enum AirStyle { Plain, Front, Side }
    public enum Intent { Auto, Plain, Front, Side }
    public enum Feature { Unknown, Flat, Wall, Gap }
    public enum Launch { Unknown, GroundJump, WallRun, Teleport, Interrupted }
    public enum Reason
    {
        Unknown, Interrupted, Jog, Turning, Flat, NoRunout, WallGeometry, Blocked,
        LandingBlocked, MissingClip, Sill, Window, Gap, Manual, Disabled,
        InvalidLimits, Stale, OutOfModel, TooShort, OutsideWindow, Fits
    }

    // All distances in metres along the approach, heights relative to takeoff.
    // null means unobserved. Ground samples must already pass the support normal test.
    public struct Takeoff
    {
        public Launch Source;
        public Intent Request;
        public bool AutoEnabled, FrontAvailable, SideAvailable;
        public float? Speed, Angle, JumpLimit;
        public Feature Feature;
        public float? Distance, Thickness, WallHeight, FaceDot, BeyondHeight;
        public float? LandingHeight, RunoutHeight, LandingMargin;
        public bool? LandingFree;
        public float? Head, Left, Right, Lintel;
        public float? SampleDistance, Uncertainty, SampleSeconds;
    }

    public readonly struct Choice
    {
        public readonly AirStyle Style;
        public readonly Reason Reason;
        public readonly float? Margin;

        internal Choice(Reason reason, float? margin = null, AirStyle style = AirStyle.Plain)
        {
            Style = style;
            Reason = reason;
            Margin = margin;
        }
    }

    public static class AirChoice
    {
        // B16 is stateful. Isolate its scratch state and force a fresh query on every call.
        [ThreadStatic] private static ClipSelector selector;

        internal static bool Known(float? x) => x.HasValue && float.IsFinite(x.Value);

        public static Choice Recommend(in Takeoff s) => Recommend(s, StyleLimits.Default);
        public static Choice Resolve(in Takeoff s) => Resolve(s, StyleLimits.Default);
        public static Choice Recommend(in Takeoff s, in StyleLimits p) => Evaluate(s, Intent.Auto, p);
        public static Choice Resolve(in Takeoff s, in StyleLimits p) =>
            s.Request == Intent.Auto && !s.AutoEnabled ? new Choice(Reason.Disabled) : Evaluate(s, s.Request, p);

        private static Choice Evaluate(in Takeoff s, Intent request, in StyleLimits p)
        {
            if (!p.Valid) return new Choice(Reason.InvalidLimits);
            if (s.Source != Launch.GroundJump) return new Choice(Reason.Interrupted);
            if (request == Intent.Plain) return new Choice(Reason.Manual);
            if (request < Intent.Auto || request > Intent.Side ||
                !Known(s.Speed) || s.Speed < 0 || !Known(s.Angle)) return new Choice(Reason.Unknown);
            if (s.Speed < p.MinSpeed) return new Choice(Reason.Jog);
            if (Math.Abs(s.Angle.Value) > p.MaxAngle) return new Choice(Reason.Turning);
            if (s.Feature == Feature.Flat) return new Choice(Reason.Flat);
            bool wall = s.Feature == Feature.Wall;
            var result = TakeoffWindow.Measure(s, p, out var window);
            if (result != Reason.Fits) return new Choice(result, window.Seconds > 0 ? window.Margin : null);
            if (!Known(s.RunoutHeight) || !s.LandingFree.HasValue ||
                !Known(s.Head) || !Known(s.Left) || !Known(s.Right)) return new Choice(Reason.Unknown);
            if (Math.Abs(s.RunoutHeight.Value - s.LandingHeight.Value) > .25f)
                return new Choice(Reason.NoRunout);
            if (!s.LandingFree.Value) return new Choice(Reason.LandingBlocked);
            if (wall && (!Known(s.Lintel) || !Known(s.FaceDot) || !Known(s.WallHeight) || !Known(s.BeyondHeight)))
                return new Choice(Reason.Unknown);
            if (wall && (s.FaceDot < p.MinFaceDot ||
                s.FaceDot > 1 || s.WallHeight < p.MinHeight || s.WallHeight > p.MaxHeight ||
                s.Thickness < .1f || s.Thickness > p.MaxThickness || Math.Abs(s.BeyondHeight.Value) > .28f))
                return new Choice(Reason.WallGeometry);

            if (!wall && s.Thickness < p.MinGap) return new Choice(Reason.Flat);
            float head = wall ? Math.Min(s.Head.Value, s.Lintel.Value) : s.Head.Value;
            float space = Math.Min(head - p.MinHead, Math.Min(s.Left.Value, s.Right.Value) - p.SideSpace);
            if (space < 0) return new Choice(Reason.Blocked, space);
            float margin = Math.Min(window.Margin, space);
            bool lowWindow = wall && s.Lintel < p.WindowHead;
            if (lowWindow && request == Intent.Front) return new Choice(Reason.Blocked, head - p.WindowHead);
            bool side = request == Intent.Auto ? lowWindow : request == Intent.Side;
            var style = side ? AirStyle.Side : AirStyle.Front;
            bool available = side ? s.SideAvailable : s.FrontAvailable;
            Span<ClipOption> options = stackalloc ClipOption[1];
            options[0] = new ClipOption((int)style, ClipKind.Jump, available,
                minSpeed: p.MinSpeed, minClearance: p.MinHead, stylized: true);
            var query = new ClipRequest(ClipKind.Jump, s.Angle.Value, s.Speed.Value,
                Math.Max(0, -s.LandingHeight.Value), LeadFoot.Any, head, true);
            int id = (selector ??= new ClipSelector()).Select(options, query, 0, 0, 0, true);
            if (id == 0) return new Choice(Reason.MissingClip, margin);
            var reason = request != Intent.Auto ? Reason.Manual :
                lowWindow ? Reason.Window : wall ? Reason.Sill : Reason.Gap;
            return new Choice(reason, margin, (AirStyle)id);
        }
    }
}
