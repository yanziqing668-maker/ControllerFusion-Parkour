using UnityEngine;

namespace ControllerFusion.Samples
{
    // One owner per player. Input, HUD and scene selection stay at the entry point.
    public sealed class ParkourSession : System.IDisposable
    {
        private readonly ControllerFusionPlayer player;
        private readonly WallRunFeedback lens;
        private bool disposed;

        public WallClipPreview Playback { get; }
        public PreviewCourse Course { get; private set; }
        public bool DynamicLens => lens && lens.DynamicLens;

        public static ParkourSession Create(ControllerFusionPlayer player)
        {
            if (!player || !player.TryGetComponent(out Animator animator)) return null;
            var playback = WallClipPreview.Create(animator);
            if (playback == null) return null;
            try { return new ParkourSession(player, playback); }
            catch { playback.Dispose(); throw; }
        }

        private ParkourSession(ControllerFusionPlayer player, WallClipPreview playback)
        {
            this.player = player;
            Playback = playback;
            lens = WallRunFeedback.Attach(player, playback.Settings);
        }

        public void Tick(in AirStyleInput input)
        {
            if (disposed) return;
            Playback.Update(input);
            Course?.Tick(player);
        }

        public void AlignPose()
        {
            if (!disposed) Playback.AlignPose(player.LayerData.GroundLayer);
        }

        public void Restart(PracticeRoute route, bool nextLane = false)
        {
            if (disposed) return;
            Course ??= new PreviewCourse(new PracticeView(player, lens));
            Course.Restart(player, route, nextLane);
        }

        public void Return()
        {
            if (!disposed) Course?.Return(player);
        }

        public void ToggleController()
        {
            if (disposed) return;
            Playback.Toggle();
            if (lens) lens.enabled = Playback.Active;
        }

        public void ToggleLens()
        {
            if (!disposed && lens) lens.DynamicLens = !lens.DynamicLens;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            try { Course?.Dispose(); }
            finally
            {
                Course = null;
                try
                {
                    if (lens)
                    {
                        lens.enabled = false;
                        Object.Destroy(lens);
                    }
                }
                finally { Playback.Dispose(); }
            }
        }
    }
}
