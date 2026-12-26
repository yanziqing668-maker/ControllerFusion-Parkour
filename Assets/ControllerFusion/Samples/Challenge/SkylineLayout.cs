using System;

namespace ControllerFusion.Samples
{
    // Local Z in metres. Keep ranges disjoint so markers stay on their own decks.
    public readonly struct SkylineLayout
    {
        public readonly float Beam, Step, Rail, Edge, Gap, Vault, UpperBeam, UpperRail, ZoneLength;
        public float Landing => Edge + Gap;
        public const float UpperBar = 64f, FirstBar = 38f, UpperStep = 36f;
        public const float LaunchEnd = 17f, Receiver = 60f, Cliff = 160f;

        public SkylineLayout(float beam, float step, float rail, float edge, float gap,
            float vault, float upperBeam, float upperRail, float zoneLength)
        {
            Beam = Limit(beam, 80, 90, 87);
            Step = Limit(step, 102, 106, 104);
            Rail = Limit(rail, 116, 120, 118);
            Edge = Limit(edge, 129, 131, 130);
            Gap = Limit(gap, 3, 4, 3.5f);
            Vault = Limit(vault, 22, 25, 23.5f);
            UpperBeam = Limit(upperBeam, 17, 21, 19);
            UpperRail = Limit(upperRail, 47, 51, 49);
            ZoneLength = Limit(zoneLength, 19, 21, 20);
        }

        public static SkylineLayout Default => new SkylineLayout(87, 104, 118, 130, 3.5f, 23.5f, 19, 49, 20);
        static float Limit(float value, float min, float max, float fallback) =>
            float.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;

        public const float SpineEdge = 23, SpineStep = 43, SpineBar = 62;
        public const float SummitRail = -194, SummitBeam = -154, SummitBar = -111;
        public const float CrownRail = -62, LowerDeck = -43, LowerBeam = -27;
    }
}
