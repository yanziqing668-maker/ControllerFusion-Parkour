using UnityEngine;

namespace ControllerFusion.Samples
{
    public enum PracticeRoute { Walls, Turns, Flow, Tunnel, Rise, Timed, Side, Flight, Window, Chain, Relay, Bend, Traverse, Fork, Bar, Pole, Orbit, Circuit, AirRelay, Summit, Spire, Weave, Grapple }

    // Play-only geometry, outside the authored course. Distances are measured from the start line.
    public sealed partial class PreviewCourse : System.IDisposable
    {
        private readonly ICourseView view;
        public PreviewCourse(ICourseView view) => this.view = view ?? throw new System.ArgumentNullException(nameof(view));

        private readonly GameObject root = new GameObject("Chain practice");
        private Pose home;
        private bool active;
        private int ground;
        private bool grappleLane;
        public bool InGrapplePractice => grappleLane;
        private string grappleHint;
        private const float PracticeOrigin = 160, CircuitOrigin = 2200, GrappleOrigin = -180;
        private const float FirstBeam = 17, BeamSpacing = 28, LastBeam = FirstBeam + 2 * BeamSpacing;
        private bool Training => link || barLane || grappleLane;
        private int lane;
        private bool rightRoof, raceSide, relay, mirrored;
        private string relayHint;
        private readonly SprintTrial trial = new SprintTrial(SprintTrialRoute.H);
        private SprintTrialReplay replay;
        private GameObject pacer;
        private bool race, chaining;
        private readonly ChainRun standard = new ChainRun(), raised = new ChainRun();
        private ChainRun chainRun;
        private GameObject rail;
        private void SetRail()
        {
            float height = chainRun == raised ? .96f : .90f;
            rail.transform.localScale = new Vector3(9, height, .42f);
            rail.transform.localPosition = new Vector3(480, height * .5f, 75);
        }
        private Renderer beam, sill;
        private void ClearView(float z)
        {
            if (beam) beam.enabled = z < 23.3f || z > 32;
            if (sill) sill.enabled = z < 11.3f || z > 19;
        }
        public string RaceStatus
        {
            get
            {
                if (circuit) return CircuitLabel;
                if (grappleLane) return grappleHint;
                if (link) return relayHint;
                if (barLane) return "Jump at yellow / neutral to swing / A or D one hand / Space to fly";
                if (relay || bend) return relayHint;
                if (chaining) return chainRun == raised ? "V 96cm   " + chainRun.Status.Replace("M retry", "V retry") : "M 90cm   " + chainRun.Status;
                if (!race) return null;
                var hud = trial.Hud;
                int passed = Mathf.Clamp(hud.NextGate - 1, 0, 4);
                string cue = hud.Status switch
                {
                    SprintStatus.Failed => hud.Reason + " | H retry",
                    SprintStatus.Finished => hud.Result + " | H retry",
                    _ => passed switch
                    {
                        0 => "Shift + W / Vault",
                        1 => "C / Slide at cyan",
                        2 => "Space / Jump at yellow",
                        3 => "Hold forward / Roll",
                        _ => "Sprint to green"
                    }
                };
                string best = hud.BestSeconds.HasValue ? $"  Best {hud.BestSeconds:F3}s" : "";
                string delta = hud.SegmentDelta.HasValue ? $"  Split {hud.SegmentDelta:+0.000;-0.000;0.000}s" : "";
                return $"{passed}/4  {hud.Seconds:F3}s  {cue}{best}{delta}";
            }
        }

        public void Tick(ControllerFusionPlayer player)
        {
            if (circuit) { TickCircuit(player); return; }
            if (grappleLane)
            {
                var motion = player.Motion;
                // Give the player time to react before the line swings past vertical.
                if (player.GrappleAnchor is Vector3 anchor)
                    grappleHint = motion.Position.z + motion.Velocity.z * .12f > anchor.z
                        ? "Release RMB now  /  Carry the swing forward"
                        : "Hold RMB  /  Steer with WASD";
                else if (motion.Position.z > LastBeam)
                    grappleHint = "Keep moving to roll on landing  /  9 retry  /  F7 back";
                else grappleHint = player.GrappleTarget.HasValue
                    ? "Diamond in sight  /  Hold RMB to swing  /  9 retry"
                    : "Aim at the next beam  /  9 retry  /  F7 back";
                return;
            }
            if (link)
            {
                if (player.PoleAiming) linkYaw = lastAngle;
                else if (player.PoleHeading.HasValue && linkYaw == 0)
                    linkYaw = leftLink ? -90 : 90;
                float linkTarget = Mathf.MoveTowardsAngle(lastAngle, linkYaw, 340 * Time.deltaTime);
                if (view.Turn(Mathf.DeltaAngle(lastAngle, linkTarget))) lastAngle = linkTarget;
                relayHint = player.PoleAiming ? "Aim / X front or Z side / Space or W to launch" : player.Motion.Position.y < 4 ? (solo ? "O retry" : "P retry") : solo ? "Follow cyan / jump at yellow / release keys" : player.Motion.Position.z < 56 && player.Motion.Position.z > 20 ? "Run through / jump again at yellow" : player.Motion.Position.z < 19 ?
                    "Shift + W / Space at yellow" : player.Motion.Position.y > 8.95f ?
                    "Release side / keep sprinting" : leftLink ? "Keep W / D on wall" : "Keep W / A on wall";
            }
            if (bend) UpdateBend(player);
            if (relay)
            {
                var body = player.Motion.Position;
                string key = mirrored ? "A" : "D";
                relayHint = body.y < 5 ? "Missed roof  /  R retry" :
                    body.y > 9.5f && player.Flow.Pose == MotionPose.Sprinting ? "Roof reached  /  R mirror" :
                    player.Flow.Pose == MotionPose.Rising ? "Mantle  /  hold sprint" :
                    body.z < 17 ? "Shift + W   /   Space on yellow" :
                    Mathf.Abs(body.x - (mirrored ? 720 : 680)) < .5f ? "Wall run   /   Space at orange" :
                    "Opposite wall   /   hold " + key + " to climb, then release";
            }
            if (chaining) chainRun.Tick(player.Motion.Position, player.Flow.Pose);
            if (!race) return;
            var pos = player.Motion.Position;
            ClearView(pos.z);
            var action = player.Flow.Pose switch
            {
                MotionPose.Vault => SprintAction.Vault,
                MotionPose.Sliding => SprintAction.Slide,
                MotionPose.Rising => SprintAction.Rise,
                MotionPose.Rolling => SprintAction.Roll,
                MotionPose.Jumping or MotionPose.Falling => SprintAction.Air,
                MotionPose.Other => SprintAction.Unknown,
                _ => SprintAction.Move
            };
            if (Time.deltaTime > 0)
                trial.Sample(new SprintFrame(Time.timeAsDouble, pos.x - 440, pos.y, pos.z, action, player.transform.eulerAngles.y));
            if (replay == null) return;
            var hud = trial.Hud;
            pacer.SetActive(hud.Status == SprintStatus.Running);
            if (!pacer.activeSelf) return;
            replay.Seek(hud.Seconds);
            var pose = replay.Pose;
            pacer.transform.position = new Vector3(440 + (float)pose.X, (float)pose.Y + .08f, (float)pose.Z);
        }

        public void Restart(ControllerFusionPlayer player, PracticeRoute route, bool nextLane = false)
        {
            // Practice colliders must be on a layer the current character can actually use.
            int layers = player.LayerData.GroundLayer;
            if (layers == 0) return;
            ground = LayerMask.NameToLayer("environment");
            if (ground < 0 || !player.LayerData.IsGroundLayer(ground))
            {
                ground = 0;
                while ((layers & (1 << ground)) == 0) ground++;
            }
            int targetLane = nextLane ? (lane + 1) % 3 : 0;
            bool right = raceSide && !rightRoof;
            float x = route switch
            {
                PracticeRoute.Grapple => GrappleOrigin,
                PracticeRoute.AirRelay or PracticeRoute.Circuit or PracticeRoute.Summit => CircuitOrigin,
                PracticeRoute.Orbit => solo && !leftLink ? 2000 : 1900,
                PracticeRoute.Pole => link && !solo && !leftLink ? 1800 : 1700,
                PracticeRoute.Bar => 1600,
                PracticeRoute.Fork => fork && !inside ? 1450 : 1300,
                PracticeRoute.Traverse => 1000,
                PracticeRoute.Bend => bend && bendSide == 1 ? 910 : 780,
                PracticeRoute.Relay => relay && !mirrored ? 720 : 680,
                PracticeRoute.Chain => 640,
                PracticeRoute.Window => 600,
                PracticeRoute.Flight => 560,
                PracticeRoute.Side => right ? 520 : 490,
                PracticeRoute.Timed => 440,
                PracticeRoute.Rise => 390,
                PracticeRoute.Tunnel => 350,
                PracticeRoute.Flow => 270 + targetLane * 22,
                PracticeRoute.Turns => 210,
                _ => PracticeOrigin
            };
            var before = player.Motor.CaptureSnapshot();
            bool shortRun = route == PracticeRoute.AirRelay;
            bool summit = route == PracticeRoute.Summit;
            bool weave = route == PracticeRoute.Weave;
            bool spire = weave || route == PracticeRoute.Spire;
            if (spire && (!circuitRoot || (weave && !spireRoot)))
            {
                bool prior = circuit;
                circuit = true;
                EnsureCircuit();
                if (weave)
                {
                    EnsureSpire();
                    spireRoot.SetActive(prior && longCourse);
                }
                circuit = prior;
                circuitRoot.SetActive(prior);
            }
            float spawnYaw = weave ? spans[WeaveIndex].Approach : finishYaw;
            var spawn = weave ? circuitRoot.transform.TransformPoint(weaveSpawn) : spire ? circuitRoot.transform.TransformPoint(landing+finishDirection*4+Vector3.up*.02f) :
                summit ? new Vector3(x,6.02f+SummitHeight,SummitStart) :
                shortRun ? new Vector3(x,6.02f+Roof,AirOrigin) :
                new Vector3(x,6.02f,route == PracticeRoute.Traverse ? -50 : 0);
            if (!player.TryResetPracticePose(spawn,spire ? Quaternion.Euler(0,spawnYaw,0) : Quaternion.identity)) return;
            if (route == PracticeRoute.Flow) lane = targetLane;
            if (route == PracticeRoute.Side) rightRoof = right;
            ClearView(0);
            view.Align(route == PracticeRoute.Grapple ? -4f : (float?)null);
            linkYaw = 0;
            circuit = spire || summit || shortRun || route == PracticeRoute.Circuit;
            solo = route == PracticeRoute.Orbit;
            link = solo || route == PracticeRoute.Pole;
            leftLink = x == 1800 || x == 2000;
            barLane = route == PracticeRoute.Bar;
            grappleLane = route == PracticeRoute.Grapple;
            traverse = route == PracticeRoute.Traverse;
            fork = route == PracticeRoute.Fork;
            inside = fork && x == 1450;
            turning = false;
            bend = fork || traverse || route == PracticeRoute.Bend;
            bendSide = traverse || x == 780 ? 1 : -1;
            lastAngle = 0;
            relay = route == PracticeRoute.Relay;
            mirrored = relay && x == 720;
            chaining = route == PracticeRoute.Chain;
            if (chaining)
            {
                chainRun = nextLane ? raised : standard;
                chainRun.Restart();
                if (rail) SetRail();
            }
            race = route == PracticeRoute.Timed;
            raceSide = route == PracticeRoute.Side;
            trial.Restart();
            replay = race && trial.Best != null ? new SprintTrialReplay(trial.Best) : null;
            if (replay != null && !pacer)
            {
                pacer = Block("Personal best pace", 0, 0, 0, 1.6f, .055f, .15f);
                Mark(pacer, Color.magenta);
            }
            if (pacer) pacer.SetActive(false);
            if (!active) home = new Pose(before.Position, before.Rotation);
            active = true;
            if (circuitRoot) circuitRoot.SetActive(circuit);
            if (training) { training.SetActive(false); Object.Destroy(training); training = null; }
            root.SetActive(!Training && !circuit);
            if (circuit)
            {
                RestartCircuit(route);
                SelectSummit(summit);
                SelectSpire(spire, !summit && !shortRun, weave);
                var steering = skylineProfile ? skylineProfile.CaptureSteering() : SteeringSettings.Default;
                view.Begin(circuitRoot, skylineMaterial, slideBeams, steering, spire ? spawnYaw : 0);
                return;
            }
            session.Exit();
            if (Training)
            {
                training = new GameObject(grappleLane ? "Grapple practice" : "Grip training");
                training.transform.position = new Vector3(PracticeOrigin, 6, 0);
                if (grappleLane) BuildGrappleLane(x - PracticeOrigin);
                else BuildTraining(x - PracticeOrigin, leftLink ? -1 : 1);
                return;
            }
            if (root.transform.childCount != 0) return;
            root.transform.position = new Vector3(PracticeOrigin, 6, 0);
            // Flat pad away from the wall lane, with 5 m reference lines and a clear runout.
            Block("Turn practice", 50, -.5f, 0, 60, 1, 120);
            for (int n = -55; n <= 55; n += 5)
            {
                var tint = n == 0 ? Color.cyan : new Color(.26f, .35f, .45f);
                Mark(Block("Lateral", 50, .003f, n, 56, .004f, .08f), tint);
                if (Mathf.Abs(n) <= 25)
                    Mark(Block("Longitudinal", 50 + n, .006f, 0, .08f, .004f, 116), tint);
            }
            // Dedicated straight lane. The lower platform leaves room for roll recovery.
            for (int i = 0; i < 3; i++)
                FlowLane(110 + i * 22, i == 0 ? .9f : i == 1 ? .72f : 1f,
                    i == 0 ? .42f : i == 1 ? .28f : .62f);
            // H: one continuous line joining the validated practice obstacles.
            var orange = new Color(1f, .45f, .08f);
            Block("Start deck", 280, -.5f, 12, 10, 1, 38);
            Mark(Block("Start", 280, .004f, 1, 10, .006f, .18f), Color.white);
            sill = Block("Speed vault", 280, .45f, 11, 10, .9f, .42f).GetComponent<Renderer>();
            Tint(sill.gameObject, orange);
            Mark(Block("Slide here", 280, .004f, 20, 10, .006f, .5f), Color.cyan);
            beam = Block("Slide beam", 280, 1.43f, 24, 10, .55f, 2.5f).GetComponent<Renderer>();
            Tint(beam.gameObject, orange);
            Mark(Block("Jump here", 280, .004f, 26, 10, .006f, .45f), Color.yellow);
            Block("Upper deck", 280, 1.39f, 37, 10, 2.78f, 14);
            Block("Finish deck", 280, -6.5f, 67, 10, 1, 48);
            Mark(Block("Finish", 280, -5.996f, 72, 10, .006f, .6f), Color.green);
            for (int i = -1; i <= 1; i += 2)
                Tint(Block("Finish post", 280 + 4.7f * i, -4, 72, .35f, 4, .35f), Color.green);
            Block("Rise lane", 230, -.5f, 14, 10, 1, 42);
            Tint(Block("Rise beam", 230, 1.43f, 12, 4, .55f, 2.5f), new Color(.95f,.45f,.1f));
            Mark(Block("Slide", 230, .004f, 8, 9, .006f, .3f), Color.cyan);
            Mark(Block("Launch", 230, .004f, 14, 9, .006f, .3f), Color.cyan);
            Block("Wall step", 230, 1.39f, 33, 9, 2.78f, 30);
            Block("Slide lane", 190, -.5f, 14, 10, 1, 42);
            Tint(Block("Low beam", 190, 1.43f, 12, 4, .55f, 2.5f), new Color(.95f,.45f,.1f));
            Mark(Block("Slide cue", 190, .004f, 8, 9, .006f, .3f), Color.cyan);
            Mark(Block("Leap cue", 190, .004f, 20, 9, .006f, .3f), Color.cyan);
            Block("Grip deck", 190, .975f, 35, 9, 1.95f, 22);
            // Two 4 m gaps, 18 m of clear runway between launches. No ceiling or forced inputs.
            Block("Flight approach", 400, -.5f, 6, 12, 1, 24);
            Block("Flight link", 400, -.5f, 31, 12, 1, 18);
            Block("Flight finish", 400, -.5f, 62, 12, 1, 36);
            Block("Flight recovery", 400, -5.5f, 38, 22, 1, 96);
            foreach (float z in new[] { 16.5f, 38.5f })
                Mark(Block("Flight takeoff", 400, .006f, z, 12, .01f, .42f), Color.yellow);
            TrickLane(440, 84);

            TrickLane(480, 60);
            Mark(Block("Gap cue", 480, .006f, 58.5f, 10, .01f, .35f), Color.yellow);
            Block("Vault deck", 480, -.5f, 73, 12, 1, 18);
            rail = Block("Speed rail", 480, .45f, 75, 9, .9f, .42f);
            SetRail();
            Tint(rail, Color.cyan);
            Block("Roll landing", 480, -6.5f, 92, 18, 1, 78);
            Mark(Block("Finish", 480, -5.994f, 108, 12, .01f, .55f), Color.green);
            BendLane(1140, 1, branch: true);
            BendLane(1290, 1, branch: true, concave: true);
            BendLane(840, 1, true);
            BendLane(620, 1);
            BendLane(750, -1);
            RelayLane(520, 1);
            RelayLane(560, -1);
            RoofLane(360, 1);
            RoofLane(330, -1);
            Block("Run up", 0, -.5f, 1, 8, 1, 18);
            Block("Short gap", 0, -.72f, 11, 8, .5f, 2);
            Block("Wall approach", 0, -.5f, 27, 8, 1, 30);
            // Keep the forward line 42.5 cm from the left wall. Centre lane allows free jumps.
            Block("Left", -.65f, 2.5f, 28, .45f, 5, 18).AddComponent<WallTraversalSurface>();
            Block("Right", 2.55f, 2.5f, 28, .45f, 5, 18).AddComponent<WallTraversalSurface>();
            Block("Roll out", 0, -6.5f, 32, 30, 1, 90);
            Block("Climb", 0, -5.6f, 60, 5, .8f, 4);
            foreach (float z in new[] { 0f, 8f, 19f, 40f, 55f })
            {
                float y = z > 42 ? -6 : 0;
                var stripe = Block("Marker", 0, y + .004f, z, 4, .006f, .22f);
                Mark(stripe, Color.cyan);
            }
        }

        private void TrickLane(float x, float end)
        {
            Block("Trick approach", x, -.5f, (end - 8) * .5f, 12, 1, end + 8);
            foreach (float z in new[] { 20f, 42f })
            {
                Mark(Block("Trick takeoff", x, .006f, z - 3.55f, 10, .01f, .35f), Color.yellow);
                Tint(Block("Trick sill", x, .45f, z, 9, .9f, .42f), Color.cyan);
            }
            foreach (float post in new[] { x - 2.2f, x + 2.2f })
                Block("Window post", post, 1.7f, 42, .4f, 3.4f, .38f);
            Block("Window lintel", x, 3.22f, 42, 4.8f, .36f, .38f);
        }

        private readonly Mesh[] bends = new Mesh[7+SpireWalls+1];
        private const float Radius = 11, Entry = 19, Offset = Radius + .425f;
        private bool link, leftLink, barLane, bend, traverse, fork, inside, turning;
        private float turnStart, linkYaw;
        private int bendSide;
        private float lastAngle;

        private void UpdateBend(ControllerFusionPlayer player)
        {
            var pos = player.Motion.Position;
            if (fork)
            {
                UpdateFork(player, pos);
                return;
            }
            float along = (pos.x - (traverse ? 1000 : bendSide > 0 ? 780 : 910)) * bendSide - Offset;
            float angle = Mathf.Atan2(Mathf.Max(0, pos.z - Entry), Mathf.Max(0, -along)) * Mathf.Rad2Deg;
            if (pos.y > 6 && pos.z > Entry && angle > lastAngle &&
                view.Turn(bendSide * (angle - lastAngle)))
            {
                lastAngle = angle;
            }
            if (traverse)
            {
                relayHint = pos.y < 1 || (pos.y < 5 && along < 48) ? "Missed  /  Y retry" :
                    pos.z < -33 ? "01  Sprint over orange" :
                    pos.z < -14 ? "02  C at blue" :
                    pos.z < Entry ? "03  Space at yellow" :
                    player.Flow.Pose == MotionPose.Rising ? "Release D   /   keep Shift + W" :
                    along < 10 && pos.y < 8.4f ? "04  D to climb anytime" :
                    along < 15 ? "05  Sprint over orange" :
                    along < 38 ? "06  C at blue" :
                    along < 70 ? "07  Run off edge   /   hold sprint" :
                    along < 90 ? "08  Vault" :
                    along < 115 ? "09  Space at yellow" :
                    along < 138 ? "10  Vault" :
                    along < 154 ? "11  Sprint to green" : "Finish   /   Y retry";
                return;
            }
            string key = bendSide > 0 ? "D" : "A";
            relayHint = pos.y < 5 ? "Missed  /  T retry" :
                pos.z < Entry ? "Shift + W   /   Space at yellow" :
                player.Flow.Pose == MotionPose.Rising ? $"Release {key}   /   keep sprinting" :
                pos.y < 8.4f ? $"Hold W + Shift   /   add {key} to climb" :
                along < 13 ? "Sprint over orange" : along < 24 ? "Run to green" : "Finish   /   T mirror";
        }

        private GameObject training;
        private bool solo;
        // Solid beams, no special sockets. The same aim and cable checks apply in any level.
        private void BuildGrappleLane(float x)
        {
            Tint(Block("Launch", x, -.5f, 1, 14, 1, 18), Ink);
            Mark(Block("Takeoff", x, .01f, 8, 14, .02f, .35f), Gold);
            Tint(Block("Recovery", x, -6.5f, 46, 44, 1, 122), Ink);
            for (int i = 0; i < 3; i++)
            {
                float z = FirstBeam + i * BeamSpacing;
                float height = 11 + 2.5f * i;
                for (int side = -1; side <= 1; side += 2)
                    Tint(Block("Pier", x + side * 10, (height - 6) * .5f, z, 1, height + 6, 3), Ink);
                Tint(Block("Anchor beam", x, height, z, 21, .7f, 4), Ice);
                Mark(Block("Release", x, -5.98f, z + 3, 16, .02f, .45f), Gold);
            }
            Tint(Block("Runout", x, -1, 122, 36, 2, 92), Ink);
            Mark(Block("Finish", x, .01f, 97, 18, .02f, .45f), Ice);
        }

        private void BuildTraining(float x, int side)
        {
            if (barLane)
            {
                Block("Swing approach", 1440, -.5f, 6, 7, 1, 22);
                Mark(Block("Takeoff", 1440, .005f, 14.5f, 7, .01f, .3f), Color.yellow);
                Block("Swing recovery", 1440, -6.5f, 40, 14, 1, 76);
                var bar = Block("Crossbar", 1440, 2.36f, 19, 6, .09f, .09f);
                bar.GetComponent<BoxCollider>().isTrigger = true;
                bar.AddComponent<SwingBar>().FreeSwing = true;
                Tint(bar, Color.magenta);
                foreach (int sign in new[] {-1, 1})
                    Block("Bar post", 1440 + sign * 3, -1.8f, 19, .12f, 8.4f, .12f);
                Block("Receiving deck", 1440, -.5f, 60, 12, 1, 62);
                Tint(Block("Finish vault", 1440, .45f, 49, 12, .9f, .42f), new Color(1,.45f,.1f));
                Mark(Block("Finish", 1440, .005f, 59, 12, .01f, .5f), Color.green);
                return;
            }
            float z = solo ? 22.25f : 58;
            Block("Runway", x, -.5f, 6, 12, 1, 22);
            Mark(Block("Takeoff", x, .005f, 14.5f, 12, .01f, .38f), Color.yellow);
            if (!solo)
            {
                var bar = Block("Crossbar", x, 2.36f, 19, 8, .09f, .09f);
                bar.GetComponent<BoxCollider>().isTrigger = true;
                bar.AddComponent<SwingBar>().FreeSwing = true;
                Tint(bar, Color.magenta);
                Block("Stride deck", x, -.5f, 42.5f, 14, 1, 27);
                Mark(Block("Second jump", x, .005f, z - 4.5f, 14, .01f, .38f), Color.yellow);
            }
            Mark(Block("Approach line", x, .009f, solo ? 9 : z - 10, .15f, .01f, 15), Color.cyan);
            Block("Recovery", x, -6.5f, z, 94, 1, 96);
            var pole = Block("Orbit", x + (solo ? 0 : side * .76f), -.5f, z, .1f, 11, .1f);
            pole.GetComponent<BoxCollider>().isTrigger = true;
            var grip = pole.AddComponent<SwingBar>();
            grip.Vertical = true;
            grip.PreferLeft = side < 0;
            grip.FreeSwing = solo;
            Tint(pole, Color.magenta);
            if (solo)
            {
                Block("Flight deck", x, -2.3f, z + 36, 24, 1, 42);
                Mark(Block("Runout", x, -1.795f, z + 38, 24, .01f, .4f), Color.green);
                return;
            }
            Block("Exit runway", x, -.5f, z + 23, 16, 1, 28);
            Mark(Block("Finish", x, .005f, z + 24, 16, .01f, .4f), Color.green);
            var deck = Block("Wall to roof", x + side * 26, 1.55f, z + 5.18f, 49, 3.1f, 8);
            deck.AddComponent<WallTraversalSurface>();
            Tint(deck, new Color(.36f,.55f,.76f));
            Tint(Block("Vault", x + side * 18, 3.55f, z + 5.18f, .42f, .9f, 8), new Color(1,.45f,.1f));
            Mark(Block("Finish", x + side * 31, 3.105f, z + 5.18f, .4f, .01f, 8), Color.green);
        }

        private void UpdateFork(ControllerFusionPlayer player, Vector3 pos)
        {
            float center = inside ? 1450 + Radius - .425f : 1300 + Offset;
            float along = pos.x - center;
            float yaw = lastAngle;
            if (!turning && player.Flow.Pose == MotionPose.Rising && along < 2)
            {
                turning = true;
                turnStart = lastAngle;
            }
            if (turning)
            {
                float progress = player.ActiveHang?.Progress ?? 1;
                yaw = turnStart + (inside ? -90 : 90) * Mathf.SmoothStep(0, 1, progress);
            }
            else if (pos.z > Entry && pos.y > 6)
                yaw = Mathf.Atan2(pos.z - Entry, Mathf.Max(0, -along)) * Mathf.Rad2Deg;
            view.Turn(yaw - lastAngle);
            lastAngle = yaw;
            relayHint = pos.y < 4 ? "U retry" :
                turning ? (pos.y > 8.5f ? "Upper   /   vault or bypass" : "Release side   /   hold sprint") :
                along > 56 ? "Finish   /   U switch" :
                along > 23 ? "Square   /   keep sprinting" :
                along > 0 ? "Lower route   /   Space at yellow" :
                pos.z < Entry ? (inside ? "Inner curve   /   Space at yellow" : "Outer curve   /   Space at yellow") :
                inside ? "A up   /   W coast" : "D up   /   W coast";
        }

        private void BendLane(float x, int side, bool extended = false, bool branch = false, bool concave = false)
        {
            const int steps = 64;
            const float height = 2.65f, width = 7;
            float cx = x + side * (concave ? Radius - .425f : Offset);
            var pad = Block("Bend entry", x, -.5f, extended ? -18 : 7, 6, 1, extended ? 76 : 26);
            Block("Bend recovery", x + side * 23, -6.5f, 22, 64, 1, 54);
            Mark(Block("Launch", x, .005f, 14.5f, 6, .01f, .28f), Color.yellow);
            var deck = new GameObject("Quarter turn") { layer = ground };
            deck.transform.SetParent(root.transform, false);
            deck.transform.localPosition = new Vector3(cx,0,Entry);
            var vertices = new System.Collections.Generic.List<Vector3>();
            var faces = new System.Collections.Generic.List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 e)
            {
                int n = vertices.Count;
                vertices.Add(a); vertices.Add((side > 0) != concave ? b : e);
                vertices.Add(c); vertices.Add((side > 0) != concave ? e : b);
                faces.AddRange(new[] { n, n+1, n+2, n, n+2, n+3 });
            }
            Vector3 down = Vector3.down * (height + 6);
            Vector3 outer = default, inner = default;
            for (int i = 0; i <= steps + (branch ? 0 : 1); i++)
            {
                float t = Mathf.Min(i, steps) * Mathf.PI / (2 * steps);
                var radial = new Vector3(-side * Mathf.Cos(t), 0, Mathf.Sin(t));
                var origin = new Vector3(i > steps ? side * (extended ? 54 : 48) : 0, height, 0);
                var a = origin + radial * Radius;
                var b = a - radial * width;
                if (branch)
                {
                    // Spread the far boundary around the turn so early and late exits
                    // both have room to run, without overlapping the tangent landing.
                    float u = 2f * i / steps;
                    b = concave ? a + radial * 50 : origin + new Vector3(
                        Mathf.Lerp(-3, 45, u), 0, Mathf.Lerp(-45, 3, u - 1));
                }
                if (i == 0) Quad(a, b, b + down, a + down);
                else
                {
                    Quad(outer, a, b, inner);
                    Quad(outer + down, inner + down, b + down, a + down);
                    Quad(outer + down, a + down, a, outer);
                    Quad(inner, b, b + down, inner + down);
                }
                outer = a; inner = b;
            }
            Quad(inner, outer, outer + down, inner + down);
            var mesh = new Mesh { name = "Bend track" };
            bends[branch ? (concave ? 4 : 3) : extended ? 2 : side > 0 ? 0 : 1] = mesh;
            mesh.SetVertices(vertices);
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateNormals();
            deck.AddComponent<MeshFilter>().sharedMesh = mesh;
            deck.AddComponent<MeshRenderer>().sharedMaterial = pad.GetComponent<Renderer>().sharedMaterial;
            deck.AddComponent<MeshCollider>().sharedMesh = mesh;
            deck.AddComponent<WallTraversalSurface>().ConfigureBend(deck.transform.position, Radius, side * Vector3.right, extended ? 4.35f : 3.8f, extended, branch);
            Tint(deck, new Color(.36f,.55f,.76f));
            float z = Entry + Radius;
            if (branch)
            {
                // A short diagonal rail leaves room to bypass it from either side.
                var hurdle = Block("Upper shortcut", cx + (concave ? -20 : 8), height + .45f,
                    Entry + (concave ? 20 : -8), 10, .9f, .42f);
                hurdle.transform.localRotation = Quaternion.Euler(0, -45, 0);
                Tint(hurdle, new Color(1, .45f, .1f));
                Block("Tangent landing", cx + 13, -.5f, z, 26, 1, 9);
                Mark(Block("Spring", cx + 19.5f, .005f, z, .32f, .01f, 9), Color.yellow);
                Tint(Block("Square", cx + 28, 1.25f, z, 8, 2.5f, 8), new Color(.4f,.64f,.76f));
                Block("Square exit", cx + 54, 2, z, 44, 1, 9);
                Tint(Block("Runout vault", cx + 42, 2.95f, z + 1.25f, .42f, .9f, 6.5f), new Color(1,.45f,.1f));
                Mark(Block("Finish", cx + 56, 2.505f, z, .4f, .01f, 9), Color.green);
                return;
            }
            Mark(Block("Grip", cx + side * 3, height - .25f, z + .01f, 6, .5f, .02f), Color.cyan);
            Tint(Block("Vault", cx + side * 13, height + .45f, z - width/2, .42f, .9f, width), new Color(1,.45f,.1f));
            if (extended)
            {
                BuildTraverse(x, cx, z, height);
                return;
            }
            Mark(Block("Exit", cx + side * 24, height + .005f, z - width/2, .4f, .01f, width), Color.green);
        }

        private void BuildTraverse(float start, float cx, float z, float h)
        {
            var amber = new Color(1, .45f, .1f);
            var blue = new Color(.12f, .45f, 1);
            Tint(Block("First vault", start, .45f, -36, 6, .9f, .42f), amber);
            Mark(Block("Slide", start, .005f, -22, 6, .01f, .5f), blue);
            Tint(Block("Underpass", start, 1.43f, -18, 6, .55f, 2.5f), blue);
            for (int i = 0; i < 8; i++)
            {
                float a = (i + .5f) * Mathf.Asin(4f / Radius) / 8;
                var strip = Block("Early grip", cx - Mathf.Sin(a) * (Radius + .01f),
                    h - .25f, Entry + Mathf.Cos(a) * (Radius + .01f), .52f, .5f, .02f);
                strip.transform.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0);
                Mark(strip, Color.cyan);
            }
            Mark(Block("Late grip", cx + 9, h - .25f, z + .01f, 6, .5f, .02f), Color.cyan);
            Mark(Block("Slide", cx + 29, h + .005f, z - 3.5f, .5f, .01f, 7), blue);
            Tint(Block("Upper tunnel", cx + 33, h + 1.43f, z - 3.5f, 2.5f, .55f, 7), blue);
            Mark(Block("Drop", cx + 53, h + .005f, z - 3.5f, .35f, .01f, 7), Color.white);
            Block("Lower promenade", cx + 82, h - 6.5f, z - 3.5f, 56, 1, 16);
            Tint(Block("Final vault", cx + 85, h - 5.55f, z - 3.5f, .42f, .9f, 16), amber);
            Mark(Block("Gap jump", cx + 108, h - 5.995f, z - 3.5f, .45f, .01f, 16), Color.yellow);
            Block("Home straight", cx + 155, h - 6.5f, z - 3.5f, 84, 1, 16);
            Tint(Block("Home vault", cx + 134, h - 5.55f, z - 3.5f, .42f, .9f, 16), amber);
            Mark(Block("Finish", cx + 154, h - 5.995f, z - 3.5f, .65f, .01f, 16), Color.green);
            foreach (int s in new[] {-1, 1})
                Tint(Block("Finish pillar", cx + 154, h - 4, z - 3.5f + s * 7.8f, .55f, 4, .55f), Color.green);
        }

        private void RelayLane(float x, int side)
        {
            const float height = 4.45f;
            Block("Relay catch", x, -6.5f, 35, 24, 1, 100);
            Block("Relay entry", x, -.5f, 7, 6, 1, 26);
            var start = Block("Kick face", x - side * .675f, 2.8f, 28, .5f, 5.6f, 18);
            start.AddComponent<WallTraversalSurface>();
            var roof = Block("Catch roof", x + side * 7.9f, height * .5f, 48, 10, height, 54);
            roof.AddComponent<WallTraversalSurface>();
            Mark(Block("Takeoff", x, .005f, 14.5f, 6, .01f, .28f), Color.yellow);
            Mark(Block("Kick cue", x - side * .415f, 2.8f, 22, .015f, 5.6f, .6f), new Color(1,.34f,.04f));
            Mark(Block("Catch edge", x + side * 3, height + .005f, 48, .18f, .01f, 54), Color.cyan);
            Mark(Block("Run out", x + side * 7.9f, height + .005f, 40, 10, .01f, .4f), Color.green);
        }

        private void RoofLane(float x, int side)
        {
            Block("Lower recovery", x, -6.5f, 42, 26, 1, 96);
            Block("Side entry", x, -.5f, 12, 7, 1, 34);
            var deck = Block("Wall to rooftop", x + side * 3.425f, 1.25f, 42, 6, 2.5f, 46);
            deck.AddComponent<WallTraversalSurface>();
            Mark(Block("Jump line", x, .005f, 14.5f, 6, .01f, .24f), Color.yellow);
            Mark(Block("Roof stripe", x + side * .52f, 2.505f, 42, .18f, .01f, 46), Color.cyan);
        }

        private void FlowLane(float x, float height, float depth)
        {
            Block("Vault approach", x, -.5f, 6, 10, 1, 26);
            Tint(Block("Sill", x, height * .5f, 11, 8, height, depth), new Color(1f, .5f, .1f));
            Mark(Block("Traverse cue", x, .004f, 7, 9, .006f, .35f), Color.cyan);
            Block("Roll runway", x, -6.5f, 44, 16, 1, 52);
        }

        private void Mark(GameObject stripe, Color color)
        {
            stripe.GetComponent<Collider>().enabled = false;
            Tint(stripe, color);
        }

        // SetPropertyBlock copies both colors, so one scratch block serves the whole course.
        private readonly MaterialPropertyBlock tint = new MaterialPropertyBlock();
        private static readonly int LegacyTint = Shader.PropertyToID("_Color");

        private void Tint(GameObject stripe, Color color)
        {
            tint.SetColor(LegacyTint, color);
            tint.SetColor(BaseTint, color);
            stripe.GetComponent<Renderer>().SetPropertyBlock(tint);
        }

        private GameObject Block(string label, float x, float y, float z, float w, float h, float d)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = label;
            part.layer = ground;
            part.transform.SetParent((circuit ? circuitRoot : training && Training ? training : root).transform, false);
            part.transform.localPosition = new Vector3(x, y, z);
            part.transform.localScale = new Vector3(w, h, d);
            return part;
        }

        public void Return(ControllerFusionPlayer player)
        {
            ClearView(0);
            if (active && player.TryResetPracticePose(home.position, home.rotation))
            {
                session.Exit();
                if (training) training.SetActive(false);
                if (circuitRoot) circuitRoot.SetActive(false);
                circuit = solo = active = race = raceSide = chaining = link = barLane = grappleLane = fork = traverse = bend = relay = false;
                if (pacer) pacer.SetActive(false);
            }
        }

        public void Dispose()
        {
            if (training) Object.Destroy(training);
            view.Dispose();
            if (skylineMaterial) Object.Destroy(skylineMaterial);
            if (circuitRoot) Object.Destroy(circuitRoot);
            Object.Destroy(root);
            foreach (var mesh in guideMeshes) if (mesh) Object.Destroy(mesh);
            foreach (var mesh in bends) if (mesh) Object.Destroy(mesh);
        }
    }
}
