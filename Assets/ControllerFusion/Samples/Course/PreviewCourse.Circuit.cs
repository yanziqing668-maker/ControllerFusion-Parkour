using UnityEngine;

namespace ControllerFusion.Samples
{
    public sealed partial class PreviewCourse
    {
        private GameObject circuitRoot;
        private bool circuit;
        private readonly CircuitSession session = new CircuitSession();
        private CircuitProfile circuitProfile;
        public SprintStatus CircuitPhase => session.Status;
        private SkylineProfile skylineProfile;
        private SkylineLayout layout;
        private readonly Renderer[] slideBeams = new Renderer[4];
        private readonly CircuitDisplay display = new CircuitDisplay();
        public string LiveCue => display.Cue;
        public string LiveTitle => display.Title;
        public string CircuitLabel => display.Label;
        public bool InCircuit => circuit;
        private const float Roof = 3f, CliffBar = SkylineLayout.Cliff, AirOrigin = CliffBar - 17f;
        private static readonly Color Ink = new Color(.105f, .17f, .31f);
        private static readonly Color Ice = new Color(.28f, .79f, .94f);
        private static readonly Color Gold = new Color(1, .67f, .12f);

        private void RestartCircuit(PracticeRoute route)
        {
            var mode = route switch
            {
                PracticeRoute.Circuit => CircuitMode.Full,
                PracticeRoute.AirRelay => CircuitMode.AirRelay,
                PracticeRoute.Summit => CircuitMode.Summit,
                PracticeRoute.Spire => CircuitMode.Spire,
                PracticeRoute.Weave => CircuitMode.Weave,
                _ => throw new System.ArgumentOutOfRangeException(nameof(route))
            };
            if (!circuitProfile) circuitProfile = Resources.Load<CircuitProfile>("CircuitProfile");
            session.Restart(mode, circuitProfile ? circuitProfile.Capture() : CircuitRules.Default, Time.time);
            display.Reset(mode);
            EnsureCircuit();
        }

        private void EnsureCircuit()
        {
            if (circuitRoot) return;
            // The generated colliders and their cues must use the same snapshot until disposal.
            skylineProfile = Resources.Load<SkylineProfile>("SkylineProfile");
            layout = skylineProfile ? skylineProfile.Capture() : SkylineLayout.Default;
            circuitRoot = new GameObject("Skyline circuit");
            circuitRoot.transform.position = new Vector3(CircuitOrigin, 6, 0);
            BuildSkyline();
            Deck(-8,SkylineLayout.LaunchEnd,0,10);
            Mark(Block("Launch",0,.01f,SkylineLayout.LaunchEnd-2.5f,10,.015f,.62f),Gold);
            Crossbar(SkylineLayout.LaunchEnd+2,2.36f).ForwardLink = Crossbar(31.8f,3.67f);
            Pole(new Vector3(0,0,45));
            BuildApproach();
            BuildRibbon();
            BuildMegastructures();
            BatchGuides(circuitRoot.transform);
        }

        private void Pole(Vector3 position)
        {
            var pole=Block("Pivot",position.x,position.y,position.z,.1f,13,.1f);
            pole.GetComponent<Collider>().isTrigger=true;
            var handle=pole.AddComponent<SwingBar>();
            handle.Vertical=handle.FreeSwing=true;
            PaintGrip(pole,true);
        }

        private Material skylineMaterial;

        // Skyline uses the otherwise unused opaque tint alpha to select a surface treatment.
        private void PaintGrip(GameObject bar,bool upright=false)
        {
            if (!skylineMaterial) { Tint(bar,Color.magenta); return; }
            bar.GetComponent<Renderer>().sharedMaterial=skylineMaterial;
            Tint(bar,new Color(1,.12f,.76f,upright ? .73f : .70f));
        }

        private void PaintDeck(GameObject deck)
        {
            if (skylineMaterial) deck.GetComponent<Renderer>().sharedMaterial=skylineMaterial;
            Tint(deck,new Color(.34f,.44f,.60f,.77f));
        }

        private void BuildSkyline()
        {
            var shell = Resources.Load<GameObject>("City/SkylineShell");
            var shader = Resources.Load<Shader>("City/Skyline");
            if (!shell || !shader || !shader.isSupported) return;
            skylineMaterial = new Material(shader);
            var city = Object.Instantiate(shell, circuitRoot.transform, false);
            // Blender +Y is down-course. FBX import faces -Z.
            city.transform.localRotation = Quaternion.Euler(0,180,0);
            foreach (var part in city.GetComponentsInChildren<MeshRenderer>())
            {
                part.sharedMaterial = skylineMaterial;
                Color tint = part.name switch
                {
                    "Pearl" => new Color(.86f,.86f,.97f),
                    "Lumen" => new Color(.38f,.96f,1,.5f),
                    "Pulse" => new Color(1,.19f,.59f,.5f),
                    "Slate" => new Color(.39f,.42f,.58f),
                    _ => new Color(.21f,.22f,.34f)
                };
                Tint(part.gameObject,tint);
            }
            var sky = Block("Dusk",220,0,300,1200,980,1200);
            sky.GetComponent<Collider>().enabled = false;
            sky.GetComponent<Renderer>().sharedMaterial = skylineMaterial;
            Tint(sky,Color.clear);
        }

        private SwingBar Crossbar(float z, float y)
        {
            var bar = Block("Transfer", 0, y, z, 9, .09f, .09f);
            bar.GetComponent<Collider>().isTrigger = true;
            var swing=bar.AddComponent<SwingBar>();
            swing.FreeSwing=true;
            PaintGrip(bar);
            for (int s=-1; s<=1; s+=2)
                Tint(Block("Mast", 4.5f*s, (y-7)/2, z, .18f, y+7, .18f), Ice);
            return swing;
        }

        private GameObject Deck(float from, float to, float top, float width)
        {
            float mid = (to + from)/2;
            var deck = Block("Deck", 0, top-1, mid, width, 2, to-from);
            PaintDeck(deck);
            for (int s=-1; s<=1; s+=2)
                Mark(Block("Edge", s*(width/2-.12f), top+.006f, mid, .22f,.01f,to-from), Ice);
            for (float z=from+3; z<to; z+=4)
                Mark(Block("Line", 0, top+.006f, z, .11f,.01f,1.6f), Color.white);
            return deck;
        }

        private bool TryStart(float now, Vector3 local) => session.Mode switch
        {
            CircuitMode.Weave => session.TryStart(now, Vector3.Dot(local - weaveSpawn, Heading(spans[WeaveIndex].Approach))),
            CircuitMode.Spire => session.TryStart(now, Vector3.Dot(local - landing, finishDirection), 4f),
            CircuitMode.AirRelay => session.TryStart(now, local.z, AirOrigin),
            CircuitMode.Summit => session.TryStart(now, local.z, SummitStart),
            _ => session.TryStart(now, local.z)
        };

        private void TickCircuit(ControllerFusionPlayer player)
        {
            var motion = player.Motion;
            view.SetRunner(motion.Position);
            if (session.Ended) return;

            var local = motion.Position - circuitRoot.transform.position;
            float now = Time.time;
            if (session.Status == SprintStatus.Ready && !TryStart(now, local)) return;
            if (session.Rules.HasFallen(local.y, inSpire, spireFloor))
            {
                if (session.TryFail()) display.Miss(session.Mode);
                return;
            }

            if (longCourse && !inSpire && Vector3.Dot(local - landing, finishDirection) >= 0)
                inSpire = true;
            if (inSpire) GuideSpire(local, player.CurrentPose == MotionPose.WallRunning);
            else if (local.z >= CliffBar) GuideRibbon(local, player.CurrentPose == MotionPose.WallRunning);

            Vector3 axis = longCourse ? goalAxis : finishDirection;
            Vector3 exit = local - (longCourse ? goalPad : landing);
            float along = Vector3.Dot(exit, axis);
            if ((!longCourse || spireIndex == SpireWalls && inSpire) &&
                along >= FinishOffset && along < LandingLength &&
                Mathf.Abs(Vector3.Dot(exit, Vector3.Cross(Vector3.up, axis))) < LandingWidth * .5f &&
                session.Rules.CanFinish(exit.y, motion.Velocity.y) && session.TryFinish(now))
            {
                display.Finish(session.Mode, session.Elapsed(now), (float)session.BestSeconds.Value);
                return;
            }
            float seconds = session.Elapsed(now);
            if (!display.NeedsRefresh(seconds)) return;
            bool summitRun = session.Mode == CircuitMode.Summit;
            string cue = inSpire ? spireCue : summitRun && local.z < 0 ? SkylineCues.SummitCue(local.z) :
                layout.ApproachCue(local.z, player.CurrentPose == MotionPose.WallRunning);
            display.Update(seconds, inSpire, summitRun, cue);
        }
    }
}
