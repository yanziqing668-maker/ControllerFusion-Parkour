using UnityEngine.InputSystem;

namespace ControllerFusion.Samples
{
    // Keep shortcut ordering and simultaneous key semantics independent of HUD rendering.
    internal static class PracticeShortcuts
    {
        internal static AirStyleInput ReadStyle(Keyboard keys) => keys == null ? default :
            new AirStyleInput(keys.xKey.isPressed, keys.zKey.isPressed,
                keys.aKey.isPressed ? -1 : keys.dKey.isPressed ? 1 : 0);

        internal static void Dispatch(Keyboard keys, ControllerFusionPlayer player, ParkourSession session)
        {
            if (keys.cKey.wasPressedThisFrame) player.TryPreviewSlide();
            if (keys.hKey.wasPressedThisFrame && player.GroundPreview != null) session.Restart(PracticeRoute.Timed);
            if (keys.nKey.wasPressedThisFrame) session.Playback.AutoStyle = !session.Playback.AutoStyle;
            if (keys.vKey.wasPressedThisFrame) session.Restart(PracticeRoute.Chain, true);
            else if (keys.mKey.wasPressedThisFrame) session.Restart(PracticeRoute.Chain);
            if (keys.lKey.wasPressedThisFrame) session.Restart(PracticeRoute.Window);
            if (keys.kKey.wasPressedThisFrame) session.Restart(PracticeRoute.Flight);
            if (keys.f12Key.wasPressedThisFrame) session.Restart(PracticeRoute.AirRelay);
            if (keys.digit9Key.wasPressedThisFrame) session.Restart(PracticeRoute.Grapple);
            if (keys.digit6Key.wasPressedThisFrame) session.Restart(PracticeRoute.Summit);
            if (keys.digit8Key.wasPressedThisFrame) session.Restart(PracticeRoute.Weave);
            if (keys.digit7Key.wasPressedThisFrame) session.Restart(PracticeRoute.Spire);
            if (keys.iKey.wasPressedThisFrame) session.Restart(PracticeRoute.Circuit);
            if (keys.oKey.wasPressedThisFrame) session.Restart(PracticeRoute.Orbit);
            if (keys.pKey.wasPressedThisFrame) session.Restart(PracticeRoute.Pole);
            if (keys.bKey.wasPressedThisFrame) session.Restart(PracticeRoute.Bar);
            if (keys.uKey.wasPressedThisFrame) session.Restart(PracticeRoute.Fork);
            if (keys.yKey.wasPressedThisFrame) session.Restart(PracticeRoute.Traverse);
            if (keys.tKey.wasPressedThisFrame) session.Restart(PracticeRoute.Bend);
            if (keys.rKey.wasPressedThisFrame) session.Restart(PracticeRoute.Relay);
            if (keys.jKey.wasPressedThisFrame) session.Restart(PracticeRoute.Side);
            if (keys.gKey.wasPressedThisFrame) session.Restart(PracticeRoute.Rise);
            if (keys.f11Key.wasPressedThisFrame)
                session.Restart(PracticeRoute.Tunnel);
            if (keys.f6Key.wasPressedThisFrame)
                session.Restart(PracticeRoute.Walls);
            if (keys.f8Key.wasPressedThisFrame)
                session.Restart(PracticeRoute.Turns);
            if (keys.f9Key.wasPressedThisFrame || keys.f10Key.wasPressedThisFrame)
                session.Restart(PracticeRoute.Flow, nextLane: keys.f10Key.wasPressedThisFrame);
            if (keys.f7Key.wasPressedThisFrame)
                session.Return();
            if (keys.f4Key.wasPressedThisFrame) session.ToggleController();
            if (keys.f5Key.wasPressedThisFrame) session.ToggleLens();
        }
    }
}
