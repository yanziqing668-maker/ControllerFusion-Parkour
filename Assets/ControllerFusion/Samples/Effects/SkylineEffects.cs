using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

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
        private MeshRenderer strips, peripheral;
        private Material blur;
        private UniversalAdditionalCameraData data;
        private CameraOverrideOption originalColor;
        private static readonly int Runner = Shader.PropertyToID("_SkylineRunner");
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
            const int count = 84;
            var v = new Vector3[count*4];
            var uv = new Vector2[v.Length];
            var idx = new int[count*6];
            for (int i=0;i<count;i++)
            {
                float a = i*2.399963f;
                var axis = new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                axis /= Mathf.Max(Mathf.Abs(axis.x),Mathf.Abs(axis.y));
                int k=i*4, j=i*6;
                for (int n=0;n<4;n++)
                {
                    v[k+n] = new Vector3(axis.x,axis.y,Mathf.Repeat(i*.754877f,1));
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
            var effect = Resources.Load<Shader>("Effects/Peripheral");
            if (!effect || !effect.isSupported || !cam.TryGetComponent(out data)) return;
            originalColor = data.requiresColorOption;
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            var collider = quad.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            quad.name = "Skyline peripheral blur";
            quad.transform.SetParent(go.transform,false);
            peripheral = quad.GetComponent<MeshRenderer>();
            peripheral.shadowCastingMode = ShadowCastingMode.Off;
            peripheral.sharedMaterial = blur = new Material(effect);
            peripheral.enabled = false;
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
            main.maxParticles = 96;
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
            sparks.Play();
        }

        private void Scatter(Vector3 point, int count, bool warm, Vector3 velocity)
        {
            if (!sparks) return;

            for (int i=0;i<count;i++)
            {
                float a = Emitted++ * 2.39996f;
                var e = new ParticleSystem.EmitParams {
                    position = point,
                    velocity = new Vector3(Mathf.Cos(a)*2,1.4f+.95f*Mathf.Sin(3*a),Mathf.Sin(a)*2)
                        - velocity*.10f,
                    startColor = warm ? new Color(1,.61f,.20f) : new Color(.37f,.91f,1),
                    startSize = .068f+.036f*Mathf.Cos(7*a), startLifetime = .34f+.1f*Mathf.Sin(a)
                };
                sparks.Emit(e,1);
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
            Vector3 root = m.Position;
            Shader.SetGlobalVector(Runner,new Vector4(root.x,root.y+.22f,root.z,1));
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
            var feet=m.Position+Vector3.up*.09f;
            if (state!=prior && prior!=null)
            {
                if (grip)
                {
                    Hit(hits,catchBar,.48f,1f);
                    Scatter(player.BarGrip ?? m.Position+Vector3.up*1.6f,7,true,m.Velocity);
                }
                else if (state==MotionPose.Dashing || (air && prior==MotionPose.Gripping) ||
                         (state==MotionPose.Jumping && prior==MotionPose.WallRunning))
                {
                    burst=1;
                    Hit(rush,sweep,.46f,1.04f);
                    Scatter(feet,10,false,m.Velocity);
                }
                else if (state==MotionPose.Jumping) Hit(rush,jump,.14f,1.05f);
                else if (state==MotionPose.Sliding) { Hit(rush,land,.16f,1.6f); Scatter(feet,12,false,m.Velocity); }
                else if (prior==MotionPose.Falling && !wall && !air && fall>2)
                {
                    pulse=Mathf.InverseLerp(2,10,fall);
                    Hit(hits,land,.20f+.2f*pulse,.94f);
                    Scatter(feet,8+(int)(pulse*14),true,m.Velocity);
                }
            }
            if (run && m.PlanarSpeed>2)
            {
                stride+=dt*m.PlanarSpeed;
                if (stride>=(wall ? 2.7f : 2.35f))
                {
                    stride=0; otherFoot=!otherFoot;
                    Hit(steps,otherFoot ? left : right,wall ? .32f : .4f,wall ? 1.3f : 1.06f);
                    if (wall) Scatter(feet + Vector3.up*.28f,5,false,m.Velocity);
                }
            }
            else stride=0;
            fall=air ? Mathf.Max(fall,-m.VerticalSpeed) : 0;
            SlidePhase = Slide && state==MotionPose.Sliding && Sliding
                ? Mathf.Clamp01(SlidePhase+dt/Mathf.Max(.1f,Slide.duration)) : 0;
            prior=state;
            speed=Mathf.Lerp(speed,m.PlanarSpeed,1-Mathf.Exp(-dt*8));
            float drive=Mathf.InverseLerp(7.8f,15,speed);
            wind.volume=Mathf.Lerp(wind.volume,.30f*Mathf.InverseLerp(2,15,speed),1-Mathf.Exp(-dt*5));
            wind.pitch=.76f+.55f*drive;
            float target = Mathf.Clamp01(.21f*Mathf.InverseLerp(7,10,speed)+.62f*drive+.7f*burst);
            target=Mathf.Max(target,SlideRush);
            Publish();
            Intensity=feedback != null && feedback.Owns(this) && feedback.DynamicLens ? Mathf.MoveTowards(Intensity,target,dt*(target>Intensity?6f:3f)) : 0;
            if (strips)
            {
                bool visible = Intensity > .05f;
                if (strips.enabled != visible) strips.enabled = visible;
                if (visible) streakMat.SetFloat(Rush,Intensity);
                if (peripheral && data)
                {
                    bool active = Intensity > (peripheral.enabled ? .34f : .43f);
                    if (active != peripheral.enabled)
                    {
                        data.requiresColorOption = active ? CameraOverrideOption.On : originalColor;
                        peripheral.enabled = active;
                    }
                    if (active) blur.SetFloat(Rush,Mathf.InverseLerp(.43f,1,Intensity));
                }
            }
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
            Shader.SetGlobalVector(Runner,Vector4.zero);
            if (peripheral) peripheral.enabled=false;
            if (data) data.requiresColorOption=originalColor;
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
            if (blur) Destroy(blur);
            if (streakMat) Destroy(streakMat);
            if (sparkMat) Destroy(sparkMat);
        }
    }
}
