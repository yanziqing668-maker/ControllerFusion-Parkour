using System;

namespace ControllerFusion.AirCore
{
    public enum ProbeState { Missing, Miss, Hit }

    // Hit means within contact reach. Heights share a world axis, speeds are in m/s.
    public readonly struct FloorProbe
    {
        public readonly ProbeState State;
        public readonly float NormalY, Height, VerticalSpeed;
        public readonly int SupportId;

        public static FloorProbe Miss => new FloorProbe(ProbeState.Miss, 0, 0, 0, 0);

        public FloorProbe(float normalY, float height, int supportId, float verticalSpeed = 0)
            : this(float.IsFinite(normalY) && normalY >= -1 && normalY <= 1 &&
                   float.IsFinite(height) && float.IsFinite(verticalSpeed)
                   ? ProbeState.Hit : ProbeState.Missing, normalY, height, supportId, verticalSpeed) { }

        private FloorProbe(ProbeState state, float normalY, float height, int id, float speed)
        {
            State = state;
            NormalY = normalY;
            Height = height;
            SupportId = id;
            VerticalSpeed = speed;
        }
    }

    public enum ContactAction { Flying, Candidate, Landed, Cancelled }
    public enum ContactReason
    {
        Inactive, Reset, Switched, LeftAirState, InvalidSample, MissingFoot, Unsupported,
        Steep, Rising, MissingAhead, Edge, SteepAhead, HeightBreak, SplitSupport,
        Stationary, Settled, Continuous, DownStep, Slope, HardImpact
    }

    public readonly struct ContactResult
    {
        public readonly ContactAction Action;
        public readonly ContactReason Reason;
        public readonly int SupportId;

        internal ContactResult(ContactAction action, ContactReason reason, int id = 0)
        {
            Action = action;
            Reason = reason;
            SupportId = id;
        }
    }

    public sealed class AirContact
    {
        private const float MinNormalY = .6f, StepHeight = .17f, RiseLimit = .05f;
        private bool active, hasFlight;
        private long lastFlight;
        private int support;
        private float previousHeight, settledTime;
        private bool tracking;

        // One sequence number per takeoff. Trigger callbacks never start a flight.
        public bool BeginFlight(long sequence)
        {
            if (hasFlight && sequence <= lastFlight) return false;
            lastFlight = sequence;
            active = hasFlight = true;
            tracking = false;
            return true;
        }

        private ContactResult Stop(ContactReason reason)
        {
            active = false;
            return new ContactResult(ContactAction.Cancelled, reason);
        }

        private ContactResult Fly(ContactReason reason)
        {
            tracking = false;
            return new ContactResult(ContactAction.Flying, reason);
        }

        private ContactResult Land(ContactReason reason, int id)
        {
            active = false;
            return new ContactResult(ContactAction.Landed, reason, id);
        }

        // ahead is sampled now, at 85 ms of horizontal travel relative to the support.
        public ContactResult Tick(float dt, bool airborne, float verticalSpeed, FloorProbe foot,
            FloorProbe ahead, float relativePlanarSpeed, bool switched = false, bool reset = false)
        {
            if (reset) return Stop(ContactReason.Reset);
            if (switched) return Stop(ContactReason.Switched);
            if (!active) return Stop(ContactReason.Inactive);
            if (!airborne) return Stop(ContactReason.LeftAirState);
            if (!float.IsFinite(dt) || dt <= 0 || !float.IsFinite(verticalSpeed) ||
                !float.IsFinite(relativePlanarSpeed) || relativePlanarSpeed < 0)
                return Fly(ContactReason.InvalidSample);
            if (foot.State == ProbeState.Missing) return Fly(ContactReason.MissingFoot);
            if (foot.State == ProbeState.Miss) return Fly(ContactReason.Unsupported);
            if (foot.NormalY < MinNormalY) return Fly(ContactReason.Steep);

            float relativeY = verticalSpeed - foot.VerticalSpeed;
            if (relativeY > RiseLimit) return Fly(ContactReason.Rising);

            float delta = ahead.Height - foot.Height;
            bool still = relativePlanarSpeed <= .15f;
            ContactReason reason;
            if (ahead.State == ProbeState.Missing) reason = ContactReason.MissingAhead;
            else if (ahead.State == ProbeState.Miss) reason = ContactReason.Edge;
            else if (ahead.NormalY < MinNormalY) reason = ContactReason.SteepAhead;
            else if (Math.Abs(delta) > StepHeight) reason = ContactReason.HeightBreak;
            else if (ahead.SupportId != foot.SupportId &&
                     Math.Abs(ahead.VerticalSpeed - foot.VerticalSpeed) > .1f)
                reason = ContactReason.SplitSupport;
            else if (still && relativeY > -6f) reason = ContactReason.Stationary;
            else
            {
                // Speed alone cannot turn a transient ledge into a hard landing.
                var confirmed = relativeY <= -6f ? ContactReason.HardImpact :
                    foot.NormalY < .99f || ahead.NormalY < .99f ? ContactReason.Slope :
                    delta < -.02f ? ContactReason.DownStep : ContactReason.Continuous;
                return Land(confirmed, foot.SupportId);
            }

            // Require observed, consecutive rest on the same body. A hitch or a missing
            // observation cannot supply evidence for time during which we did not sample.
            if (still && relativeY >= -.25f && ahead.State != ProbeState.Missing)
            {
                bool same = tracking && support == foot.SupportId && dt <= .05f &&
                    Math.Abs(foot.Height - previousHeight - foot.VerticalSpeed * dt) <= .03f;
                settledTime = same ? settledTime + dt : 0;
                tracking = true;
                support = foot.SupportId;
                previousHeight = foot.Height;
                if (settledTime >= .10f - 1e-6f) return Land(ContactReason.Settled, support);
            }
            else tracking = false;
            return new ContactResult(ContactAction.Candidate, reason, foot.SupportId);
        }
    }
}
