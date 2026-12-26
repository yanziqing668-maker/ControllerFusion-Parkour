using UnityEngine;
using UnityEngine.Rendering;

namespace ControllerFusion.Samples
{
    // Local to the generated track. No gameplay colliders or camera input.
    public sealed class SkylineEffects : MonoBehaviour
    {
        private ControllerFusionPlayer player;
        private CircuitFeedback feedback;
        internal SlideLens Slide { get; private set; }
        internal float SlidePhase { get; private set; }
        public float SlideRush => Slide && Sliding ? Mathf.Clamp01(Slide.rush.Evaluate(SlidePhase)) : 0;
        private AudioSource wind, hits, steps, rush;
        private AudioClip catchBar, sweep, jump, land, left, right;
        private ParticleSystem sparks;
        private Material streakMat, sparkMat;
        private Mesh streaks;
        private MeshRenderer strips;
        private Transform view, leftFoot, rightFoot;
        private Vector2 focus;
        private float travel, opening, skim, impact;
        private static readonly int Flow = Shader.PropertyToID("_Flow");
        private static readonly int Rush = Shader.PropertyToID("_Rush");
        private MotionPose? prior;
        private float stride, burst, speed, fall, pulse;
        private bool otherFoot;
        private Vector3 last;
        internal float Speed => speed;
        internal float Burst => burst;
        internal float Landing => pulse;
        internal bool Gripping => prior == MotionPose.Gripping;
        internal bool Sliding => prior == MotionPose.Sliding;
        public float Intensity { get; private set; }
        public int Voices { get; private set; }
        public int Emitted { get; private set; }

        private static AudioClip Clip(string key) => Resources.Load<AudioClip>("SkylineAudio/" + key);
        private AudioSource Source()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0;
            s.dopplerLevel = 0;
            return s;
        }

        public void Begin(ControllerFusionPlayer p, CircuitFeedback channel, SlideLens slide)
        {
            feedback?.Stop(this);
            player = p;
            var animator = p.GetComponentInChildren<Animator>();
            leftFoot = animator && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.LeftFoot) : null;
            rightFoot = animator && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightFoot) : null;
            feedback = channel;
            feedback?.Bind(this);
            if (!wind)
            {
                Slide = slide ? slide : Resources.Load<SlideLens>("SlideLens");
                wind = Source(); hits = Source(); steps = Source(); rush = Source();
                wind.clip = Clip("FlightWind"); wind.loop = true;
                catchBar = Clip("CatchBar"); sweep = Clip("Sweep");
                jump = Clip("Jump"); land = Clip("Land");
                left = Clip("Footstep01"); right = Clip("Footstep02");
                BuildStreaks();
                BuildSparks();
            }
            ResetRun();
            Publish();
            if (wind.clip) wind.Play();
        }

        private void ResetRun()
        {
            speed = burst = pulse = stride = fall = Intensity = 0;
            prior = null;
            focus = Vector2.zero;
            travel = opening = skim = impact = 0;
            last = player.Motion.Position;
            Voices = Emitted = 0;
            wind.volume = 0;
            hits.Stop(); steps.Stop(); rush.Stop();
            if (strips) strips.enabled = false;
            if (sparks) { sparks.Clear(); if (!sparks.isPlaying) sparks.Play(); }
        }

        private void BuildStreaks()
        {
            var cam = Camera.main;
            var shader = Resources.Load<Shader>("Effects/Rush");
            if (!cam || !shader || !shader.isSupported) return;
            var go = new GameObject("Peripheral speed lines");
            go.transform.SetParent(cam.transform,false);
            go.transform.localPosition = Vector3.forward;
            view = cam.transform;
            // Each primary has a shorter, slightly delayed neighbouring filament.
            const int count = 64;
            var v = new Vector3[count*4];
            var uv = new Vector2[v.Length];
            var idx = new int[count*6];
            for (int i=0;i<count;i++)
            {
                int pair = i / 2;
                float seed = Mathf.Repeat((pair + .5f) * .754877f, 1);
                float a = pair * 2.399963f + (i % 2) * (.018f + .027f * seed);
                var axis = new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                axis /= Mathf.Max(Mathf.Abs(axis.x),Mathf.Abs(axis.y));
                int k=i*4, j=i*6;
                for (int n=0;n<4;n++)
                {
                    v[k+n] = new Vector3(axis.x,axis.y,seed + i % 2);
                    uv[k+n] = new Vector2(n%2,n/2);
                }
                idx[j]=k; idx[j+1]=k+1; idx[j+2]=k+2;
                idx[j+3]=k+1; idx[j+4]=k+3; idx[j+5]=k+2;
            }
            streaks = new Mesh { name="Rush", vertices=v, uv=uv, triangles=idx };
            streaks.bounds = new Bounds(Vector3.zero,Vector3.one*4);
            go.AddComponent<MeshFilter>().sharedMesh = streaks;
            strips = go.AddComponent<MeshRenderer>();
            strips.shadowCastingMode = ShadowCastingMode.Off;
            strips.receiveShadows = false;
            strips.sharedMaterial = streakMat = new Material(shader);
            strips.enabled = false;
            streaks.UploadMeshData(true);
        }

        // Visual response only. Keep the published speed, burst, landing and rush curves independent.
        private void FlowLines(in MotionSnapshot motion, float slide, float dt)
        {
            if (!strips) return;
            float acceleration = Mathf.InverseLerp(.45f, 4.5f, motion.PlanarSpeed - speed);
            float kick = Mathf.Max(burst * burst * burst, acceleration * .65f);
            float pace = Mathf.InverseLerp(6f, 15f, speed);
            float target = Gripping ? 0f : Mathf.Max(Mathf.Sqrt(Intensity), kick);
            opening = Mathf.MoveTowards(opening, target, dt * (Gripping ? 7f : 10f));
            bool visible = Intensity > .05f && opening > .02f;
            if (strips.enabled != visible) strips.enabled = visible;
            if (!visible) { focus = Vector2.zero; opening = 0; return; }

            // The vanishing point follows a bounded fraction of the camera-relative travel.
            Vector3 local = view.InverseTransformDirection(motion.Velocity);
            var aim = new Vector2(Mathf.Clamp(local.x * .026f, -.19f, .19f),
                                  Mathf.Clamp(local.y * .014f, -.095f, .13f));
            focus = Vector2.Lerp(focus, aim, 1f - Mathf.Exp(-12f * dt));
            // Integrate speed rather than scaling absolute shader time across a speed change.
            travel += dt * (.64f + pace * 1.18f + kick * 1.05f + slide * .48f) * (.45f + .55f * opening);
            // Fold the lines down on impact, then expand briefly through the roll.
            float beat = pulse > 0f ? pulse * (1.6f - 2.6f * pulse / Mathf.Max(impact, .001f)) : kick;
            streakMat.SetFloat(Rush, opening);
            streakMat.SetVector(Flow, new Vector4(focus.x, focus.y + .045f, travel, beat));
        }

        private void BuildSparks()
        {
            var shader = Resources.Load<Shader>("Effects/Sparks");
            if (!shader || !shader.isSupported) return;
            var go = new GameObject("Contact motes");
            go.transform.SetParent(transform,false);
            sparks = go.AddComponent<ParticleSystem>();
            sparks.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = sparks.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 64;
            main.gravityModifier = .65f;
            main.playOnAwake = false;
            var emission = sparks.emission; emission.enabled = false;
            var shape = sparks.shape; shape.enabled = false;
            var size = sparks.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,1,1,0));
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = sparkMat = new Material(shader);
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = .06f; renderer.lengthScale = 1.65f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            sparks.Play();
        }

        private void BarSparks(Vector3 point, Vector3 velocity)
        {
            if (!sparks) return;

            for (int i=0;i<7;i++)
            {
                float a = Emitted++ * 2.39996f;
                var e = new ParticleSystem.EmitParams {
                    position = point,
                    velocity = new Vector3(Mathf.Cos(a)*2,1.4f+.95f*Mathf.Sin(3*a),Mathf.Sin(a)*2)
                        - velocity*.10f,
                    startColor = new Color(1,.61f,.20f),
                    startSize = .068f+.036f*Mathf.Cos(7*a), startLifetime = .34f+.1f*Mathf.Sin(a)
                };
                sparks.Emit(e,1);
            }
        }

        private enum Trace { Step, Scrape, Wall, Push, Land }

        // One world-space pool. Events leave short fans at the point of departure.
        private void Trail(in MotionSnapshot m, Trace kind, int count)
        {
            if (!sparks) return;
            Vector3 forward = Vector3.ProjectOnPlane(m.Velocity, Vector3.up).normalized;
            if (forward.sqrMagnitude < .5f) forward = m.Rotation * Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, forward);
            bool push = kind == Trace.Push;
            bool wall = kind == Trace.Wall || (push && prior == MotionPose.WallRunning);
            bool landHit = kind == Trace.Land;
            bool skimGround = kind == Trace.Step || kind == Trace.Scrape;
            Vector3 origin = m.Position + Vector3.up * .075f - forward * .14f;
            float away = 0f;
            if (wall && leftFoot && rightFoot)
            {
                // Last displayed trailing boot still describes the wall at takeoff.
                Vector3 l = leftFoot.position, r = rightFoot.position;
                Vector3 foot = Vector3.Dot(l - r, forward) < 0 ? l : r;
                if ((foot - m.Position).sqrMagnitude < 2.25f)
                {
                    origin = foot;
                    away = -Mathf.Clamp(Vector3.Dot(foot - m.Position, side) * 4f, -1f, 1f);
                }
            }
            if (kind == Trace.Step) origin += side * (otherFoot ? -.13f : .13f);
            float back = push ? 4.7f : landHit ? 1.7f : 3.1f;
            float spread = landHit ? 1.7f + 2.1f * pulse : push ? 1.55f : .85f;
            float duration = skimGround ? .135f : landHit ? .17f + .09f * pulse : .19f;
            Color tint = landHit ? new Color(1f,.76f,.44f,.74f) :
                skimGround ? new Color(.56f,.87f,1f,.49f) : new Color(.27f,.88f,1f,.88f);
            for (int i = 0; i < count; ++i)
            {
                int k = Emitted++;
                float u = Mathf.Repeat(k * .618034f, 1f);
                float v = Mathf.Repeat(k * .414214f, 1f);
                float fan = (i % 2 == 0 ? 1f : -1f) * (.25f + .75f * u);
                float lift = wall ? .9f * (v - .5f) : .24f + v * (landHit ? 1.2f : .54f);
                float height = push && !wall ? u * .72f : 0f;
                var e = new ParticleSystem.EmitParams {
                    position = origin + side * (.10f * fan) + Vector3.up * height,
                    velocity = -forward * (back * (.62f + .7f * v))
                        + side * (fan * spread + away * 1.45f) + Vector3.up * lift,
                    startSize = (skimGround ? .028f : .048f) * (.70f + .66f * u),
                    startLifetime = duration * (.70f + .44f * v),
                    startColor = tint
                };
                sparks.Emit(e, 1);
            }
        }

        private void Hit(AudioSource s, AudioClip clip, float gain, float pitch)
        {
            if (!clip) return;
            s.pitch=pitch;
            s.PlayOneShot(clip,gain);
            Voices++;
        }

        private void Update()
        {
            if (!player || Time.deltaTime<=0) return;
            var m = player.Motion;
            float dt=Time.deltaTime;
            if ((m.Position-last).sqrMagnitude > 100) ResetRun();
            last=m.Position;
            var state=player.CurrentPose;
            bool wall=state==MotionPose.WallRunning;
            bool run=wall || state==MotionPose.Sprinting || state==MotionPose.Running;
            bool grip=state==MotionPose.Gripping;
            bool air=state==MotionPose.Falling || state==MotionPose.Jumping;
            burst=Mathf.MoveTowards(burst,0,dt*1.95f);
            pulse=Mathf.MoveTowards(pulse,0,dt*4);
            bool dynamicView = feedback != null && feedback.Owns(this) && feedback.DynamicLens;
            if (state!=prior && prior!=null)
            {
                if (grip)
                {
                    Hit(hits,catchBar,.48f,1f);
                    if (!player.SwingPhase.HasValue)
                        BarSparks(player.BarGrip ?? m.Position+Vector3.up*1.6f, m.Velocity);
                }
                else if (state==MotionPose.Dashing || (air && prior==MotionPose.Gripping) ||
                         (state==MotionPose.Jumping && prior==MotionPose.WallRunning))
                {
                    burst=1;
                    Hit(rush,sweep,.46f,1.04f);
                    Trail(m, Trace.Push, 10);
                }
                else if (state==MotionPose.Jumping) Hit(rush,jump,.14f,1.05f);
                else if (state==MotionPose.Sliding)
                {
                    Hit(rush,land,.16f,1.6f);
                    Trail(m, Trace.Scrape, 9);
                }
                else if (prior==MotionPose.Falling && !wall && !air && fall>2)
                {
                    pulse=Mathf.InverseLerp(2,10,fall);
                    impact = pulse;
                    Hit(hits,land,.20f+.2f*pulse,.94f);
                    Trail(m, Trace.Land, 8 + (int)(pulse * 12));
                }
            }
            if (run && m.PlanarSpeed>2)
            {
                stride+=dt*m.PlanarSpeed;
                if (stride>=(wall ? 2.7f : 2.35f))
                {
                    stride=0; otherFoot=!otherFoot;
                    Hit(steps,otherFoot ? left : right,wall ? .32f : .4f,wall ? 1.3f : 1.06f);
                    if (wall) Trail(m, Trace.Wall, 4);
                    else if (dynamicView && m.PlanarSpeed > 8f) Trail(m, Trace.Step, 3);
                }
            }
            else stride=0;
            if (dynamicView && state == MotionPose.Sliding && prior == state && m.PlanarSpeed > 5f)
            {
                skim += dt * m.PlanarSpeed;
                if (skim >= .72f)
                {
                    skim = Mathf.Repeat(skim, .72f);
                    Trail(m, Trace.Scrape, 3);
                }
            }
            else skim = 0;
            fall=air ? Mathf.Max(fall,-m.VerticalSpeed) : 0;
            SlidePhase = Slide && state==MotionPose.Sliding && Sliding
                ? Mathf.Clamp01(SlidePhase+dt/Mathf.Max(.1f,Slide.duration)) : 0;
            prior=state;
            speed=Mathf.Lerp(speed,m.PlanarSpeed,1-Mathf.Exp(-dt*8));
            float drive=Mathf.InverseLerp(7.8f,15,speed);
            wind.volume=Mathf.Lerp(wind.volume,.30f*Mathf.InverseLerp(2,15,speed),1-Mathf.Exp(-dt*5));
            wind.pitch=.76f+.55f*drive;
            float target = Mathf.Clamp01(.21f*Mathf.InverseLerp(7,10,speed)+.62f*drive+.7f*burst);
            float slide = SlideRush;
            target=Mathf.Max(target,slide);
            Publish();
            Intensity=feedback != null && feedback.Owns(this) && feedback.DynamicLens ? Mathf.MoveTowards(Intensity,target,dt*(target>Intensity?6f:3f)) : 0;
            FlowLines(m, slide, dt);
        }

        public void EmitCrossbarTouch(Vector3 point)
        {
            if (isActiveAndEnabled && player && feedback != null && feedback.Owns(this))
                BarSparks(point, player.Motion.Velocity);
        }

        private void Publish()
        {
            if (feedback == null || !feedback.Owns(this)) return;
            feedback.Active = true;
            feedback.Speed = speed;
            feedback.Burst = burst;
            feedback.Landing = pulse;
            feedback.Gripping = Gripping;
            feedback.Sliding = Sliding;
            feedback.Slide = Slide;
            feedback.SlidePhase = SlidePhase;
        }

        private void OnDisable()
        {
            feedback?.Stop(this);
            feedback = null;
            if (strips) strips.enabled=false;
            if (wind) { wind.Stop(); hits.Stop(); steps.Stop(); rush.Stop(); }
            if (sparks) sparks.Clear();
        }

        private void OnDestroy()
        {
            if (strips) Destroy(strips.gameObject);
            if (streaks) Destroy(streaks);
            if (streakMat) Destroy(streakMat);
            if (sparks) Destroy(sparks.gameObject);
            if (sparkMat) Destroy(sparkMat);
        }
    }
}
