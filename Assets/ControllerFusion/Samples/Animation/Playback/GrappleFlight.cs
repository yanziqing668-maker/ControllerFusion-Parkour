namespace ControllerFusion.Samples
{
    // A release owns only its uninterrupted free flight. A new catch, wall,
    // landing or reset discards the sequence without queuing another action.
    internal struct GrappleFlight
    {
        private int turn;
        private float remaining;
        public bool Active { get; private set; }
        public bool Recovering { get; private set; }
        internal float Reach { get; private set; }

        internal void Begin()
        {
            this = default;
            Active = true;
        }

        internal BlendPose Next(ControllerFusionPlayer player, AirPoseProbe probe, GrappleStyle style, float dt)
        {
            if (remaining > 0)
            {
                remaining -= dt;
                if (remaining > 0) return BlendPose.None;
            }
            // Give the next valid anchor priority during the rising arc.
            if (turn == 0 && player.Motion.VerticalSpeed > 0 && player.GrappleTarget.HasValue)
            {
                Reach = UnityEngine.Mathf.MoveTowards(Reach, 1, dt / (style.releaseTime + style.reachTime));
                return BlendPose.None;
            }
            Reach = 0;
            if (!probe.HasTurnRoom(style.turnSeconds + style.landingLead))
            {
                Active = false;
                Recovering = true;
                return BlendPose.None;
            }

            remaining += style.turnSeconds;
            return (turn++ % 3) switch
            {
                0 => BlendPose.Layout,
                1 => BlendPose.SideTwist,
                _ => BlendPose.FrontAir
            };
        }
    }
}
