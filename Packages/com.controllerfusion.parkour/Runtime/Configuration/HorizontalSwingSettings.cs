using UnityEngine;

namespace ControllerFusion
{
    // Values are copied at catch, so a live Inspector edit cannot move a release window mid-swing.
    [System.Serializable]
    public sealed class HorizontalSwingSettings
    {
        [Header("Catch limits (metres)")]
        public CrossbarReach runningCatch = new CrossbarReach(.93f, 1.28f, 1.58f, 1.96f);
        public CrossbarReach wallCatch = new CrossbarReach(1.14f, 1.26f, 1.45f, 2.04f);

        [Header("Swing")]
        [Range(60,80)] public float amplitudeDegrees = 70;
        [Range(0,18)] public float forwardExtraDegrees = 12;
        [Range(2,5)] public float cycleRate = 3.2f;
        [Range(2,6)] public float entryRateLimit = 4.65f;
        [Range(.15f,1.3f)] public float directPhase = .54f;
        [Range(6,20)] public float freeSpeed = 12.4f;
        [Range(1,9)] public float freeLift = 5.6f;
        [Range(6,20)] public float targetSpeed = 14.5f;
        [Range(6,20)] public float linkSpeed = 13.4f;
    }

    [System.Serializable]
    public struct CrossbarReach
    {
        [Min(0)] public float maxLead, minimumHeight;
        public Vector2 radiusRange;

        public CrossbarReach(float lead, float height, float minRadius, float maxRadius)
        {
            maxLead = lead;
            minimumHeight = height;
            radiusRange = new Vector2(minRadius, maxRadius);
        }

        internal bool Allows(float lead, float height, float radius) =>
            lead <= maxLead && height >= minimumHeight && radius >= radiusRange.x && radius <= radiusRange.y;
    }

    internal readonly struct SwingTuning
    {
        internal readonly float Amplitude, Extra, Rate, EntryLimit, DirectPhase;
        readonly float freeSpeed, freeLift, targetSpeed, linkSpeed;
        internal SwingTuning(HorizontalSwingSettings s)
        {
            Amplitude = Mathf.Clamp(s.amplitudeDegrees,60,80)*Mathf.Deg2Rad;
            Extra = Mathf.Clamp(s.forwardExtraDegrees,0,90-Amplitude*Mathf.Rad2Deg)*Mathf.Deg2Rad;
            Rate = Mathf.Clamp(s.cycleRate,2,5);
            EntryLimit = Mathf.Clamp(s.entryRateLimit,Rate,6);
            DirectPhase = Mathf.Clamp(s.directPhase,.15f,1.3f);
            freeSpeed = Mathf.Clamp(s.freeSpeed,6,20);
            freeLift = Mathf.Clamp(s.freeLift,1,9);
            targetSpeed = Mathf.Clamp(s.targetSpeed,6,20);
            linkSpeed = Mathf.Clamp(s.linkSpeed,6,20);
        }

        // Position deltas are relative to the current root. Correct gravity for discrete physics steps.
        internal Vector3 Launch(Vector3 forward, Vector3? target, Vector3? link, float gravity, float dt)
        {
            if (target is Vector3 delta)
            {
                var planar = Vector3.ProjectOnPlane(delta,Vector3.up);
                float time = Mathf.Max(.1f,planar.magnitude/targetSpeed);
                return planar/time + Vector3.up*Lift(delta.y,time,gravity,dt);
            }
            if (link is Vector3 next)
            {
                float time = (Vector3.Dot(next,forward)-.72f)/linkSpeed;
                if (time>.4f && time<1.2f)
                    return forward*linkSpeed + Vector3.up*Lift(next.y-1.60f,time,gravity,dt);
            }
            return forward*freeSpeed + Vector3.up*freeLift;
        }

        static float Lift(float height,float time,float gravity,float dt) =>
            Mathf.Clamp(height/time-gravity*(time+dt)*.5f,2,7);
    }
}
