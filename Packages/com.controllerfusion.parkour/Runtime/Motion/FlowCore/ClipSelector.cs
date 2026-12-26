using System;

namespace ControllerFusion.FlowCore
{
    public enum ClipKind { None, Start, Land, Idle, Arc, Pivot, Slide, Rise, LandingIdle, Vault, Jump, Kick, Roll }
    public enum LeadFoot { Any, Left, Right }

    public readonly struct ClipRequest
    {
        public readonly ClipKind Kind;
        public readonly float Direction, Speed, Drop, Clearance;
        public readonly LeadFoot Foot;
        public readonly bool AllowStyle;

        public ClipRequest(ClipKind kind, float direction, float speed, float drop, LeadFoot foot,
            float clearance, bool allowStyle = false)
        {
            Kind = kind;
            Direction = direction;
            Speed = speed;
            Drop = drop;
            Foot = foot;
            Clearance = clearance;
            AllowStyle = allowStyle;
        }

        internal bool Valid => Kind > ClipKind.None && Kind <= ClipKind.Roll &&
            Math.Abs(Direction) <= 180 && Speed >= 0 && Speed <= float.MaxValue &&
            Drop >= 0 && Drop <= float.MaxValue && Foot >= LeadFoot.Any && Foot <= LeadFoot.Right &&
            Clearance >= 0 && Clearance <= float.MaxValue;
    }

    // A row exists only for an explicitly configured clip. All intervals are closed.
    public readonly struct ClipOption
    {
        public readonly int Id, Priority;
        public readonly ClipKind Kind;
        public readonly bool Available, Stylized;
        public readonly LeadFoot Foot;
        public readonly float MinSpeed, MaxSpeed, MinDrop, MaxDrop, MinClearance, MinAngle, MaxAngle;

        public ClipOption(int id, ClipKind kind, bool available, int priority = 0,
            float minSpeed = 0, float maxSpeed = float.MaxValue,
            float minAngle = -180, float maxAngle = 180, LeadFoot foot = LeadFoot.Any,
            float minDrop = 0, float maxDrop = float.MaxValue, float minClearance = 0, bool stylized = false)
        {
            Id = id;
            Kind = kind;
            Available = available;
            Priority = priority;
            MinSpeed = minSpeed;
            MaxSpeed = maxSpeed;
            MinAngle = minAngle;
            MaxAngle = maxAngle;
            Foot = foot;
            MinDrop = minDrop;
            MaxDrop = maxDrop;
            MinClearance = minClearance;
            Stylized = stylized;
        }

        internal bool Compatible(in ClipRequest r) => Id > 0 && Available && Kind == r.Kind &&
            (!Stylized || r.AllowStyle) && (Foot == LeadFoot.Any || Foot == r.Foot) &&
            MinAngle >= -180 && MaxAngle <= 180 && MinAngle <= r.Direction && r.Direction <= MaxAngle &&
            MinDrop >= 0 && MaxDrop <= float.MaxValue && MinDrop <= r.Drop && r.Drop <= MaxDrop &&
            MinClearance >= 0 && r.Clearance >= MinClearance &&
            MinSpeed >= 0 && MaxSpeed <= float.MaxValue && MinSpeed <= MaxSpeed;
    }

    public sealed class ClipSelector
    {
        private int selected;
        private double lockedUntil, lastTime;
        public void Clear()
        {
            selected = 0;
            lockedUntil = lastTime = 0;
        }

        // Call with unique stable IDs. Zero delegates to the native pose.
        public int Select(ReadOnlySpan<ClipOption> options, in ClipRequest request, double now,
            double lockSeconds, float hysteresis, bool hardInterrupt = false)
        {
            if (!request.Valid || !(now >= 0 && now < double.MaxValue && lockSeconds >= 0 &&
                now + lockSeconds < double.MaxValue && hysteresis >= 0 && hysteresis <= float.MaxValue))
            {
                Clear();
                return 0;
            }
            if (hardInterrupt || now < lastTime) Clear();
            lastTime = now;
            ClipOption best = default;
            bool keep = false;
            for (int i = 0; i < options.Length; i++)
            {
                ref readonly var option = ref options[i];
                if (!option.Compatible(request)) continue;
                bool inRange = request.Speed >= option.MinSpeed && request.Speed <= option.MaxSpeed;
                if (option.Id == selected)
                    keep = now < lockedUntil || (!inRange && hysteresis > 0 &&
                        request.Speed >= option.MinSpeed - hysteresis &&
                        request.Speed <= option.MaxSpeed + hysteresis);
                if (!inRange) continue;
                if (best.Id == 0 || option.Priority > best.Priority ||
                    (option.Priority == best.Priority && option.Id < best.Id)) best = option;
            }
            if (keep) return selected;
            if (best.Id != selected) lockedUntil = now + lockSeconds;
            selected = best.Id;
            return selected;
        }
    }
}
