using System;

namespace ControllerFusion.StrideCore
{
    public enum TurnAction { KeepRunning, Sidestep, BrakeLeft, BrakeRight }

    public readonly struct TurnDecision
    {
        public readonly TurnAction Action;
        public readonly bool Triggered;
        public readonly int Direction; // -1 left, +1 right, 0 running

        internal TurnDecision(TurnAction action, bool triggered, int direction)
        {
            Action = action;
            Triggered = triggered;
            Direction = direction;
        }
    }

    public sealed class TurnArbiter
    {
        private enum Intent { Forward, Left, Right, Reverse }

        private Intent pending, committed;
        private int direction, sweepSign;
        private bool tracking;
        private double anchor, stable, pause, sinceChange, inhibit;

        public void Reset()
        {
            pending = committed = Intent.Forward;
            direction = sweepSign = 0;
            tracking = false;
            anchor = stable = pause = sinceChange = inhibit = 0;
        }

        // Yaw in degrees, positive to the right. Null means released.
        public TurnDecision Update(float dt, float? desiredYaw, float actualYaw, float speed, Stride gait)
        {
            if (!float.IsFinite(dt) || dt <= 0 || dt > 0.2f ||
                !float.IsFinite(actualYaw) || (desiredYaw.HasValue && !float.IsFinite(desiredYaw.Value)) ||
                !float.IsFinite(speed) || speed < 0)
            {
                Reset();
                return default;
            }

            if (!desiredYaw.HasValue || speed < 0.6f)
            {
                pending = Intent.Forward;
                stable = 0;
                pause += dt;
                if (pause >= 0.16) Reset();
                return default;
            }

            pause = 0;
            double desired = desiredYaw.Value;
            double delta = Signed(desired - actualYaw);
            double angle = Math.Abs(delta);
            sinceChange += dt;
            inhibit = Math.Max(0, inhibit - dt);
            double change = Signed(desired - anchor);
            if (!tracking)
            {
                tracking = true;
                anchor = desired;
            }
            else if (Math.Abs(change) >= 30)
            {
                // A single snap to the rear is distinct from sweeping around the compass.
                int sign = Math.Sign(change);
                if (sinceChange < 0.36 && sweepSign == sign && Math.Abs(change) < 150)
                    inhibit = 0.36;
                else if (sinceChange < 0.12)
                    inhibit = 0.12;
                if (committed == Intent.Reverse) committed = Intent.Forward;
                sweepSign = Math.Abs(change) < 150 ? sign : 0;
                anchor = desired;
                sinceChange = stable = 0;
            }

            bool reversing = pending == Intent.Reverse || committed == Intent.Reverse;
            bool lateral = committed == Intent.Left || committed == Intent.Right;
            Intent intent = angle >= (reversing ? 135 : 155) ? Intent.Reverse :
                committed != Intent.Reverse && angle >= (lateral ? 42 : 60) && angle <= 125 ?
                    (delta < 0 ? Intent.Left : Intent.Right) : Intent.Forward;

            if (intent != pending)
            {
                pending = intent;
                stable = 0;
            }
            stable += dt;
            if (intent == Intent.Forward || inhibit > 0)
            {
                if (angle < 42 && stable >= 0.10) committed = Intent.Forward;
                return default;
            }

            bool fire = committed != intent;
            if (fire)
            {
                if (stable + 1e-7 < (intent == Intent.Reverse ? 0.15 : 0.10))
                    return default;

                committed = intent;
                direction = delta < 0 ? -1 : 1;
                // Near the antipode the angle sign jitters. Prefer the loaded foot,
                // then a deterministic right brake, and latch for this reversal.
                if (intent == Intent.Reverse && angle >= 175)
                    direction = gait.Confidence >= 0.5f && gait.Confidence <= 1 &&
                        gait.Support == SupportSide.Left ? -1 : 1;
            }
            TurnAction action = intent != Intent.Reverse ? TurnAction.Sidestep :
                direction < 0 ? TurnAction.BrakeLeft : TurnAction.BrakeRight;
            return new TurnDecision(action, fire, direction);
        }

        private static double Signed(double degrees)
        {
            double value = degrees % 360;
            return value > 180 ? value - 360 : value < -180 ? value + 360 : value;
        }
    }
}
