#nullable enable
namespace MotionAudit
{
    // Paths are conditional on session creation. No baked key or copy is verified by TSV.
    internal static class Routes
    {
        internal const string Loop = "MotionSession.foreach(original)";
        internal const string Find = "MotionSet.Find";

        internal static string Consumer(Target row) => row.Id switch
        {
            "Movement/Boost" => "MotionSession.UpdateGait",
            "Animator/Wall Run" or "Animator/Wall Jump" => "MotionSession.direct + " + Loop,
            _ when Named(row.Id) => "MotionSession.OverrideClip + " + Loop,
            _ when row.Animator => Loop,
            _ when row.Prefix == "Pose" => "GroundBlend + MotionSession",
            _ when row.Prefix == "Root" => "GroundMotionPreview.Load/Sample",
            _ => Find
        };

        // MotionSession constructor lines 92-97 and 113-120.
        internal static bool Named(string id) => id is
            "Animator/A_Dash" or "Animator/A_Jump" or "Animator/A_Falling Idle" or
            "Animator/A_LightLanding" or "Animator/B_HumanoidIdle" or "Animator/A_Sprinting Forward Roll" or
            "Animator/B_HumanoidWalk" or "Animator/B_HumanoidRun" or "Animator/A_LightStop" or
            "Animator/A_MediumStop" or "Animator/A_HardStop";

        internal static string BeforeLoop(Target target, Slot? first)
        {
            if (!target.Animator)
                return first?.Valid == true ? "slot " + first.Clip : Fallback(target.Id);
            if (Named(target.Id))
            {
                if (first?.Valid == true && first.Original != "")
                    return "suppress named fallback; retain controller before loop";
                return target.Id == "Animator/A_HardStop" ?
                    "try baked BoostEnd then Stop_Front if false; key/copy unknown" :
                    "try baked named source + key; copy unknown; false retains controller";
            }
            if (target.Id is "Animator/Wall Run" or "Animator/Wall Jump")
                return "direct baked wall override; key unknown";
            return "no named override; retain controller before loop";
        }

        internal static string Fallback(string id) => id switch
        {
            "Movement/Boost" => "baked Boost unknown; if absent no UpdateGait swap",
            "Root/Stop_Front" => "try baked human BoostEnd_Root then Stop_Front_Root; extract unknown; missing pair -> EaseInOut",
            "Root/Walk" or "Root/WalkStop" or "Root/Jog" or "Root/JogStop" or "Root/Boost" =>
                "try baked " + id.Substring(5) + "_Root; extract unknown; missing pair -> EaseInOut",
            "Pose/HangSwing" => "first controller Hanging Idle if present; else unbound",
            "Pose/ExitLeft" or "Pose/ExitRight" => "Resources AirClips/FlowWall" + id.Substring(5) + " unknown; else unbound",
            "Pose/FrontAir" or "Pose/SideAir" => "baked " + id.Substring(5) + " pose copy unknown; else unbound or copy failure",
            "Pose/Layout" => "Resources AirClips/FlowFrontAir_B unknown; else unbound",
            "Pose/SideTwist" => "Resources AirClips/FlowSideAir_C unknown; else unbound",
            "Pose/WalkStart" or "Pose/JogStart" or "Pose/Land" or "Pose/Idle" or "Pose/ArcLeft" or
            "Pose/ArcRight" or "Pose/PivotLeft" or "Pose/PivotRight" or "Pose/Slide" or "Pose/Rise" or
            "Pose/LandingIdle" or "Pose/SprintLand" => "valid FlowProfile transition required; baked pose/turn copy unknown",
            _ => "no fallback evidence"
        };
    }
}
