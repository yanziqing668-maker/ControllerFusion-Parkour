using static ControllerFusion.Samples.SkylineLayout;

namespace ControllerFusion.Samples
{
    internal static class SkylineCues
    {
        internal const string Goal = "Aim the pole at the green gate";

        internal static string Wall(bool running, float progress, float side) =>
            running ? "SPACE in gold / Kick to the bar" :
            progress > .70f ? "Hold W through the bar" :
            side > 0 ? "Left wall / Hold W" : "Right wall / Hold W";

        internal static string SummitCue(float z) =>
            z < SummitRail ? "Sprint over the rail" :
            z < -179 ? "Jump at gold" :
            z < SummitBeam + 1 ? "Straight: C at cyan   /   Right: jump to roof" :
            z < -129 ? "Merge to the white line" :
            z < SummitBar ? "Jump to the bars" :
            z < -86 ? "Hold W through both bars" :
            z < CrownRail ? "Sprint over the rail" :
            z < LowerDeck ? "Jump down to the spine" :
            z < LowerBeam ? "C at cyan" : "Jump to the launch deck";

        internal static string ApproachCue(this in SkylineLayout layout, float z, bool wallRunning) =>
            z < LaunchEnd ? "Jump at gold" :
            z < Receiver + 5 ? "Hold W through the bars" :
            z < layout.Beam + 1 ? "C at cyan" :
            z < layout.Step ? "Jump to the roof" :
            z < layout.Rail + 1 ? "Sprint over the rail" :
            z < layout.Landing + .5f ? "Jump the gap" :
            z < Cliff ? "Jump to the bar" :
            wallRunning ? "SPACE in the gold zone" : "Hold W to release    /    Space to launch";

        // Distance remaining to the feed bar measured along the current runway.
        internal static string RunwayCue(this in SkylineLayout layout, int span, float ahead) => span switch
        {
            0 when ahead > FirstBar - layout.Vault => "Vault and center on the bar",
            2 when ahead > UpperBar - layout.UpperBeam => "C at cyan",
            2 when ahead > UpperBar - UpperStep => "Jump and climb",
            2 when ahead > UpperBar - layout.UpperRail => "Vault the rail",
            3 when ahead > SpineBar - SpineEdge => "Aim down the spine / Jump the gap",
            3 when ahead > SpineBar - SpineStep => "Jump and climb",
            _ => "Jump at gold / Hold W"
        };

        internal static string WeaveCue(this in SkylineLayout layout, float metres) =>
            metres < layout.ZoneLength ? "Left to right / SPACE at gold" :
            metres < 2 * layout.ZoneLength ? "Right to left / SPACE at gold" :
            metres < 3 * layout.ZoneLength ? "Left to right / SPACE at gold" :
            "SPACE at gold / Catch the bar";
    }
}
