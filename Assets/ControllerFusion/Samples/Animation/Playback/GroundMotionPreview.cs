using Animancer;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

namespace ControllerFusion.Samples
{
    // Sample on an isolated skeleton once. Native Humanoid controllers can't blend
    // directly with an Animancer output on the same Animator.
    internal sealed class GroundMotionPreview : IGroundMotionPreview
    {
        private const string Folder = "Assets/ControllerFusion/Animations/CLazyRunnerActionAnimPack/Animations/P1_CLazyMovement/";
        internal AnimancerComponent Mixer { get; }
        private readonly ControllerFusionPlayer player;
        private readonly AnimationCurve walk, run, sprint;

        internal GroundMotionPreview(Animator source, ControllerFusionPlayer player, MotionSet set, ParkourLibrary baked)
        {
            library = set;
            this.player = player;
            var root = new GameObject("Ground pose sampler") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var hips = source.GetBoneTransform(HumanBodyBones.Hips);
                var branch = hips;
                while (branch.parent && branch.parent != source.transform) branch = branch.parent;
                CopyBones(branch, root.transform);
                var animator = root.AddComponent<Animator>();
                animator.avatar = source.avatar;
                animator.applyRootMotion = true;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var mixer = root.AddComponent<AnimancerComponent>();
                mixer.Animator = animator;
                mixer.Graph.PauseGraph();
                walk = Sample(baked, mixer, "Walk", "WalkStop", .26f);
                run = Sample(baked, mixer, "Jog", "JogStop", .36f);
                sprint = Sample(baked, mixer, "Boost", "Stop_Front", .57f);
                Mixer = mixer;
                mixer.Stop();
                mixer.Graph.PauseGraph();
                animator.applyRootMotion = false;
                animator.Rebind();
            }
            catch { Object.Destroy(root); throw; }
        }

        private static void CopyBones(Transform src, Transform parent)
        {
            var bone = new GameObject(src.name).transform;
            bone.SetParent(parent, false);
            bone.SetLocalPositionAndRotation(src.localPosition, src.localRotation);
            bone.localScale = src.localScale;
            foreach (Transform child in src) CopyBones(child, bone);
        }

        private readonly MotionSet library;
        private AnimationClip Load(ParkourLibrary baked, string name)
        {
            var slot=library ? library.Find("Root/"+name) : null;
            if(slot && slot.Valid) return slot.clip;
            if (name == "Stop_Front")
            {
                var end = baked.Load<AnimationClip>(Folder + "Mvm_Dash_End/CLazy@Mvm_BoostEnd_Root.FBX");
                if (end && end.humanMotion) return end;
            }
            string dir = name == "Stop_Front" ? "Stop" : name;
            return baked.Load<AnimationClip>(Folder + "Mvm_8way_" + dir +
                "/CLazy@Mvm_" + name + "_Root.FBX");
        }

        private AnimationClip Extract(ParkourLibrary baked, AnimationClip source,string key)
        {
            string variant = "extract";
            var row=library ? library.Find("Root/"+key) : null;
            if(row && row.Valid && row.clip==source)return Object.Instantiate(source);
            var clip = baked.Copy(source, variant);
            try
            {
#if UNITY_EDITOR
                if (baked.Baking)
                {
                    var settings = AnimationUtility.GetAnimationClipSettings(clip);
                    settings.loopBlendPositionXZ = false;
                    settings.keepOriginalPositionXZ = true;
                    AnimationUtility.SetAnimationClipSettings(clip, settings);
                    clip.events = System.Array.Empty<AnimationEvent>();
                    baked.Store(source, variant, clip);
                }
#endif
                return clip;
            }
            catch
            {
                Object.Destroy(clip);
                throw;
            }
        }

        private AnimationCurve Sample(ParkourLibrary baked, AnimancerComponent mixer, string gait, string stop, float duration)
        {
            var from = Load(baked, gait);
            var to = Load(baked, stop);
            var fallback = AnimationCurve.EaseInOut(0, 1, duration, 0);
            if (!from || !to) return fallback;
            AnimationClip loop = null, brake = null;
            try
            {
                loop = Extract(baked, from,gait);
                brake = Extract(baked, to,stop);
                // Only these session-only clip copies are dynamic. Restore the prior warning mask.
                var restore = OptionalWarning.DynamicAnimation.DisableTemporarily();
                try
                {
                    const float step = .02f;
                    mixer.Play(loop);
                    mixer.Evaluate(0);
                    mixer.Evaluate(.1f);
                    mixer.Play(brake, .09f).FadeGroup?.SetEasing(Easing.Sine.InOut);
                    var curve = new AnimationCurve();
                    curve.AddKey(0, 1);
                    float peak = 0, prior = 1;
                    for (int i = 1; i * step < duration; i++)
                    {
                        mixer.Evaluate(step);
                        float speed = Mathf.Abs(mixer.Animator.deltaPosition.z) / step;
                        peak = Mathf.Max(peak, speed);
                        float authored = peak > .01f ? speed / peak : 1;
                        // Keep short steps responsive and bound the slide even on a long clip.
                        float limit = Mathf.Lerp(fallback.Evaluate(i * step), authored, gait == "Boost" ? .25f : .45f);
                        prior = Mathf.Min(prior, limit, (duration - i * step) / .1f);
                        curve.AddKey(i * step, prior);
                    }
                    curve.AddKey(duration, 0);
                    return peak > .1f ? curve : fallback;
                }
                finally { restore.Enable(); }
            }
            finally
            {
                if (loop) Object.Destroy(loop);
                if (brake) Object.Destroy(brake);
            }
        }

        public MomentumPolicy Momentum { get; internal set; }

        private float turnAge, duration, startYaw, targetYaw, entrySpeed, previousStep;
        private Vector3 entryDirection;
        private bool reverse;
        private float lastCorner = float.NegativeInfinity;
        private float continuousUntil;
        internal float Bank { get; private set; }
        internal float Brace { get; private set; }
        internal BlendPose TurnClip { get; private set; }

        internal void CancelTurn()
        {
            duration = Bank = Brace = 0;
            TurnClip = 0;
        }

        internal BlendPose TakeTurn()
        {
            var value = TurnClip;
            TurnClip = 0;
            return value;
        }

        public Vector3 VelocityChange(PlayerMovementState state, Vector3 current, Vector3 target, out float? yaw)
        {
            yaw = null;
            float dt = Time.fixedDeltaTime;
            if (Time.fixedTime - previousStep > dt * 1.6f) CancelTurn();
            previousStep = Time.fixedTime;
            target *= state is PlayerWalkingState ? 1.6f : state is PlayerSprintingState ? 1.12f : 1.18f;
            float requested = Mathf.Atan2(target.x, target.z) * Mathf.Rad2Deg;
            float facing = player.Motion.Rotation.eulerAngles.y;
            float delta = Mathf.DeltaAngle(facing, requested);
            // During a chained corner the body can lag a full quarter-turn behind input.
            bool redirect = duration > 0 && Mathf.Abs(Mathf.DeltaAngle(targetYaw, requested)) > 36f;
            bool inputReversal = !redirect || Mathf.Abs(Mathf.DeltaAngle(targetYaw, requested)) >= 145f;
            if (redirect)
                CancelTurn();

            if (duration == 0 && current.magnitude > 4.2f && target.sqrMagnitude > 12 &&
                Mathf.Abs(delta) >= 62 && Vector3.Angle(current, target) >= 55)
            {
                reverse = inputReversal && Mathf.Abs(delta) >= 155f && Vector3.Angle(current, target) >= 150f;
                startYaw = facing;
                targetYaw = facing + delta;
                entryDirection = current.normalized;
                entrySpeed = current.magnitude;
                float fast = Mathf.InverseLerp(4, 9.52f, entrySpeed);
                duration = reverse ? Mathf.Lerp(.43f, .54f, fast) : Mathf.Lerp(.24f, .34f, fast);
                turnAge = 0;
                // A rapid WASD circle is one continuous stride. Restarting a side-step
                // every quarter turn repeatedly rewinds the same supporting foot.
                if (!reverse && (redirect || Time.fixedTime - lastCorner < .42f))
                    continuousUntil = Time.fixedTime + .44f;
                lastCorner = Time.fixedTime;
                TurnClip = !reverse && Time.fixedTime < continuousUntil ? 0 : reverse ? (delta > 0 ? BlendPose.PivotRight : BlendPose.PivotLeft)
                    : (delta > 0 ? BlendPose.ArcRight : BlendPose.ArcLeft);
            }
            if (duration > 0)
            {
                turnAge += dt;
                float t = Mathf.Clamp01(turnAge / duration);
                targetYaw += Mathf.DeltaAngle(targetYaw, requested);
                float pivot = reverse ? Mathf.InverseLerp(.12f, .90f, t) : t;
                yaw = Mathf.SmoothStep(startYaw, targetYaw, pivot);
                float load = Mathf.Sin(Mathf.PI * t);
                Bank = (reverse ? .42f : 1f) * Mathf.Sign(targetYaw - startYaw) * load;
                Brace = reverse ? load : 0;
                Vector3 desired;
                if (reverse)
                {
                    // Brake along the incoming line, plant, then push off in the new direction.
                    const float plant = .39f;
                    desired = t < plant
                        ? entryDirection * (entrySpeed * Mathf.SmoothStep(1, 0, t / plant))
                        : target * Mathf.SmoothStep(0, 1, (t - plant) / (1 - plant));
                }
                else
                {
                    float speed = Mathf.Lerp(entrySpeed, target.magnitude, t) * (1 - .28f * load);
                    desired = Quaternion.Euler(0, yaw.Value, 0) * Vector3.forward * speed;
                }
                if (t >= 1) duration = Bank = Brace = 0;
                return Vector3.ClampMagnitude(desired - current, 62f * dt);
            }
            float ratio = current.magnitude / Mathf.Max(.01f, target.magnitude);
            float acceleration = Vector3.Dot(target, current) < 0 ? 42f :
                Mathf.Lerp(16f, 32f, Mathf.SmoothStep(0, 1, ratio * 2f));
            if (state is PlayerWalkingState) acceleration = 9f;
            return Vector3.ClampMagnitude(target - current, acceleration * dt);
        }

        public float GaitRate(float speed, float original)
        {
            float stride = player.CurrentPose switch
            {
                MotionPose.Walking => 1.65f,
                MotionPose.Running => 5.25f,
                MotionPose.Sprinting => 8.5f,
                _ => 0
            };
            return stride > 0 ? Mathf.Clamp(speed / stride, .85f, 1.22f) : original;
        }

        public float Brake(float seconds)
        {
            var state = player.CurrentPose;
            var curve = state == MotionPose.LightStopping ? walk :
                state == MotionPose.HardStopping ? sprint : run;
            return curve.Evaluate(seconds);
        }
    }
}
