using UnityEngine;

namespace ControllerFusion.Samples
{
    public sealed class PracticeView : ICourseView
    {
        private readonly ControllerFusionPlayer player;
        private SkylineClearance clearance;
        private SkylineEffects effects;
        private SkylineContacts contacts;
        private float heading;
        private SteeringSettings steering;

        private readonly WallRunFeedback lens;

        public PracticeView(ControllerFusionPlayer player, WallRunFeedback lens)
        {
            this.player = player;
            this.lens = lens;
        }

        public void Align(float? pitch = null)
        {
            if (player.CameraRig is CinemachineFusionCameraRig rig) rig.AlignPracticeView(pitch);
        }

        public bool Turn(float delta)
        {
            if (!(player.CameraRig is CinemachineFusionCameraRig rig)) return false;
            rig.TurnPracticeView(delta);
            return true;
        }

        public void Begin(GameObject root, Material surfaces, Renderer[] beams, SteeringSettings steering, float initial)
        {
            heading = initial;
            this.steering = steering;
            if (initial != 0) Turn(initial);
            if (!clearance && player.CameraRig is CinemachineFusionCameraRig rig)
                clearance = rig.gameObject.AddComponent<SkylineClearance>();
            if (clearance) clearance.Overheads = beams;
            if (!effects) effects = root.AddComponent<SkylineEffects>();
            if (surfaces && !contacts) contacts = root.AddComponent<SkylineContacts>();
            if (contacts) contacts.Bind(player, surfaces);
            effects.Begin(player, lens ? lens.Track : null, lens && lens.Settings ? lens.Settings.slide : null);
        }

        public void ShowCrossbarTouch(Vector3 point)
        {
            if (effects) effects.EmitCrossbarTouch(point);
        }

        public void SetRunner(Vector3 position)
        {
            if (clearance) clearance.Runner = position;
        }

        public void Follow(float target)
        {
            float next = Mathf.MoveTowardsAngle(heading, target, steering.TurnRate * Time.deltaTime);
            if (Turn(Mathf.DeltaAngle(heading, next))) heading = next;
        }

        public void Follow(in ArcSample arc)
        {
            if (arc.Along < 0 || (arc.Outer && !arc.Running && arc.Progress < .5f))
            {
                Follow(arc.Approach);
                return;
            }
            float threshold = arc.Section switch
            {
                ArcSection.Ribbon => steering.RibbonExit,
                ArcSection.Weave => steering.WeaveExit,
                _ => steering.SpireExit
            };
            bool leaving = !arc.Running && arc.Progress > threshold;
            // Ribbon blends its exit. The upper switchbacks immediately target the departure.
            float target = leaving ? arc.Exit : arc.Tangent;
            if (!leaving || arc.Section == ArcSection.Ribbon)
                target = Mathf.Lerp(arc.Approach, target, Mathf.Clamp01(arc.Along / (arc.Outer ? 4f : 2f)));
            Follow(target);
        }

        public void Dispose()
        {
            if (clearance) Object.Destroy(clearance);
            // Effects are destroyed with the generated root.
        }
    }
}
