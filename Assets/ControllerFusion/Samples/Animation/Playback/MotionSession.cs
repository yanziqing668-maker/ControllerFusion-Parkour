#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

namespace ControllerFusion.Samples
{
    // Owns the temporary controller, sampler and clip copies for one player.
    // The authoring assets and baked library are borrowed and never destroyed here.
    internal sealed class MotionSession : System.IDisposable
    {
        private const string Root = "Assets/ControllerFusion/Animations/";
        private const string Pack = Root + "CLazyRunnerActionAnimPack/Animations/P6_CLazyWallRun/";
        private readonly Animator animator;
        private readonly RuntimeAnimatorController original;
        private readonly AnimatorOverrideController preview;
        private readonly ControllerFusionPlayer player;
        private readonly System.Collections.Generic.List<AnimationClip> copies = new();
        private readonly WallContactPose body;
        private readonly GroundMotionPreview ground;
        private readonly IGroundMotionPreview priorGround;
        private readonly AnimationClip runKey, jog, boost;
        private bool boosting;
        private readonly GroundContact contact;
        private readonly MotionSet motions;
        private readonly bool ownsArt;
        internal MotionArt Art { get; }
        internal float WallCycle { get; }
        private readonly GroundBlend blend;
        private bool disposed;

        internal MotionSet Settings => motions;
        internal GroundMotionPreview Ground => ground;
        internal GroundContact Contact => contact;
        internal GroundBlend Blend => blend;
        internal CoatHem Hem { get; }
        internal PonytailMotion Hair { get; }
        internal bool Active => !disposed && animator && animator.runtimeAnimatorController == preview;

        internal static MotionSession Create(Animator animator)
        {
            MotionSession instance = null;
            try
            {
                var baked = ParkourLibrary.Open();
                try
                {
                    instance = CreateFromLibrary(animator, baked);
                    if (instance != null) baked.CommitBake();
                }
                finally { baked.Release(); }
                return instance;
            }
            catch
            {
                instance?.ReleaseOwned();
                throw;
            }
        }

        private static MotionSession CreateFromLibrary(Animator animator, ParkourLibrary baked)
        {
            if (!animator || !animator.isHuman || !animator.runtimeAnimatorController || animator.runtimeAnimatorController !=
                baked.Load<RuntimeAnimatorController>(Root + "Fusion_Locomotion.controller"))
                return null;
            var run = baked.Load<AnimationClip>(Pack + "WallRun_High_Dash/CLazy@HiWall_LDash_Loop.FBX");
            var kick = baked.Load<AnimationClip>(Pack + "WallJump_Cross/CLazy@Wall_Jump_Cross_All_L.FBX");
            if (!run || !kick || !run.humanMotion || !kick.humanMotion) return null;
            var set=MotionSet.Load();
            var profile = set && set.flow ? set.flow : baked.Load<FlowProfile>(FlowProfile.Path);
            if (!profile || !profile.Valid())
            {
                Debug.LogWarning("Check FlowProfile clips, transition curves and contact windows. Using original controller.");
                return null;
            }
            return new MotionSession(animator, run, kick, profile, set, baked);
        }

        private MotionSession(Animator target, AnimationClip run, AnimationClip kick, FlowProfile profile, MotionSet set, ParkourLibrary baked)
        {
            motions = set;
            animator = target;
            player = target.GetComponent<ControllerFusionPlayer>();
            original = animator.runtimeAnimatorController;
            priorGround = player.GroundPreview;
            try
            {
                Art = Resources.Load<MotionArt>(MotionArt.Key);
                if (!Art)
                {
                    Art = ScriptableObject.CreateInstance<MotionArt>();
                    Art.hideFlags = HideFlags.DontSave;
                    ownsArt = true;
                }
                preview = new AnimatorOverrideController(original);
                preview.hideFlags = HideFlags.DontSave;
                // The controller mirrors its left clips on right-hand contacts.
                var wallKey = baked.Load<AnimationClip>(Root + "Clips/Wall Run.anim");
                var wallSlot = set ? set.Find("Animator/Wall Run") : null;
                preview[wallKey] = run;
                preview[baked.Load<AnimationClip>(Root + "Clips/Wall Jump.anim")] = kick;
                // Direct entry removes the old transition's lead-in. Keep the dash handoff at the same time.
                OverrideClip(baked, "A_Dash", "P1_CLazyMovement/Mvm_8way_Dash/CLazy@Mvm_Dash", 0.08f);
                OverrideClip(baked, "A_Jump", "P3_CLazyJump/Jmp_Base/CLazy@Jmp_Base_A", airborne: true);
                OverrideClip(baked, "A_Falling Idle", "P3_CLazyJump/Jmp_Air_Loop/CLazy@Jump_Down_A_Loop", airborne: true, loop: true);
                OverrideClip(baked, "A_LightLanding", "P3_CLazyJump/Jmp_Land/CLazy@Land_Base_Wait");
                const string idle = "P1_CLazyMovement/Mvm_Idle/CLazy@Idle_Wait_A";
                OverrideClip(baked, "B_HumanoidIdle", idle, loop: true);
                contact = new GroundContact(animator, profile, Art);
                ground = new GroundMotionPreview(animator, player, set, baked) { Momentum = profile.momentum };
                blend = new GroundBlend(animator, ground.Mixer, profile, set, Art,
                    (source, turn) => Pose(baked, source, turn));
                if(!blend.Bound(BlendPose.HangSwing)) foreach (var clip in original.animationClips)
                    if (clip.name == "Hanging Idle") { blend.RegisterHang(clip); break; }
                if(!blend.Bound(BlendPose.ExitLeft)) blend.RegisterExit(BlendPose.ExitLeft, Resources.Load<AnimationClip>("AirClips/FlowWallExitLeft"));
                if(!blend.Bound(BlendPose.ExitRight)) blend.RegisterExit(BlendPose.ExitRight, Resources.Load<AnimationClip>("AirClips/FlowWallExitRight"));
                const string jumps = Root + "CLazyRunnerActionAnimPack/Animations/P3_CLazyJump/";
                if(!blend.Bound(BlendPose.FrontAir)) blend.RegisterAir(BlendPose.FrontAir, Pose(baked, baked.Load<AnimationClip>(
                    jumps + "Jmp_Front_Air/CLazy@Jmp_FrontAir_A.FBX"), false));
                if(!blend.Bound(BlendPose.SideAir)) blend.RegisterAir(BlendPose.SideAir, Pose(baked, baked.Load<AnimationClip>(
                    jumps + "Jmp_Side_Air/CLazy@Jmp_SideAir_A.FBX"), false));
                if(!blend.Bound(BlendPose.Layout)) blend.RegisterAir(BlendPose.Layout, Resources.Load<AnimationClip>("AirClips/FlowFrontAir_B"));
                if(!blend.Bound(BlendPose.SideTwist)) blend.RegisterAir(BlendPose.SideTwist, Resources.Load<AnimationClip>("AirClips/FlowSideAir_C"));
                OverrideClip(baked, "A_Sprinting Forward Roll", "P3_CLazyJump/Jmp_Land/CLazy@Land_Roll_Move");
                const string movement = "P1_CLazyMovement/Mvm_8way_";
                OverrideClip(baked, "B_HumanoidWalk", movement + "Walk/CLazy@Mvm_Walk", loop: true);
                OverrideClip(baked, "B_HumanoidRun", movement + "Jog/CLazy@Mvm_Jog", loop: true);
                OverrideClip(baked, "A_LightStop", movement + "WalkStop/CLazy@Mvm_WalkStop");
                OverrideClip(baked, "A_MediumStop", movement + "JogStop/CLazy@Mvm_JogStop");
                if (!OverrideClip(baked, "A_HardStop", "P1_CLazyMovement/Mvm_Dash_End/CLazy@Mvm_BoostEnd"))
                    OverrideClip(baked, "A_HardStop", movement + "Stop/CLazy@Mvm_Stop_Front");
                runKey = baked.Load<AnimationClip>(Root + "Clips/B_HumanoidRun.anim");
                if(set && set.slots!=null)
                    foreach(var slot in set.slots)
                    {
                        if(!slot || !slot.original || !slot.Valid || !slot.id.StartsWith("Animator/"))continue;
                        // The wall slot already has a preview override. Selecting the
                        // controller's original clip must replace that override too.
                        if(slot != wallSlot && slot.clip==slot.original && slot.eventDelay==0)continue;
                        var source = slot == wallSlot && Art.CanUseLoop(slot) ? Art.wallLoop : slot.clip;
                        var clip=Object.Instantiate(source);
                        copies.Add(clip);
                        var events=slot.original.events;
                        foreach(var e in events)e.time=Mathf.Min(e.time+slot.eventDelay,clip.length-.01f);
                        clip.events=events;
                        preview[slot.original]=clip;
                    }
                if (!wallSlot && Art.CanUseLoop(null)) preview[wallKey] = Art.wallLoop;
                WallCycle = preview[wallKey].length;
                jog = preview[runKey];
                boost = baked.Load<AnimationClip>(Root +
                    "CLazyRunnerActionAnimPack/Animations/" + movement + "Boost/CLazy@Mvm_Boost.FBX");
                var sprint=set ? set.Find("Movement/Boost") : null;
                if(sprint && sprint.Valid) boost=sprint.clip;
                player.GroundPreview = ground;
                animator.runtimeAnimatorController = preview;
                body = animator.gameObject.AddComponent<WallContactPose>();
                Hem = CoatHem.Attach(animator, player, set, Art.follow);
                Hair = PonytailMotion.Attach(animator, player, set, Art.follow);
            }
            catch
            {
                ReleaseOwned();
                throw;
            }
        }

        private AnimationClip Pose(ParkourLibrary baked, AnimationClip source, bool turn)
        {
            if (!source || !source.humanMotion) return null;
            string variant = turn ? "turn" : "pose";
            var clip = baked.Copy(source, variant);
            copies.Add(clip);
#if UNITY_EDITOR
            if (baked.Baking)
            {
                clip.hideFlags = HideFlags.DontSave;
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = false;
                if (turn)
                {
                    settings.loopBlendOrientation = false;
                    settings.keepOriginalOrientation = false;
                    settings.loopBlendPositionXZ = false;
                }
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                clip.events = System.Array.Empty<AnimationEvent>();
                baked.Store(source, variant, clip);
            }
#endif
            return clip;
        }

        private bool OverrideClip(ParkourLibrary baked, string originalName, string sourcePath, float leadIn = 0f, bool airborne = false, bool loop = false)
        {
            var row=motions ? motions.Find("Animator/"+originalName) : null;
            if(row && row.original && row.Valid)return true;
            var source = baked.Load<AnimationClip>(
                Root + "CLazyRunnerActionAnimPack/Animations/" + sourcePath + ".FBX");
            var key = baked.Load<AnimationClip>(Root + "Clips/" + originalName + ".anim");
            if (!source || !source.humanMotion || !key) return false;
            string variant = originalName;
            var clip = baked.Copy(source, variant);
            copies.Add(clip);
#if UNITY_EDITOR
            if (baked.Baking)
            {
                clip.hideFlags = HideFlags.DontSave;
                clip.name = source.name;
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = loop;
                if (originalName == "A_LightLanding")
                {
                    // The crouch lives in the joints. Align the stance to its lowest foot.
                    settings.loopBlendPositionY = false;
                    settings.keepOriginalPositionY = false;
                    settings.heightFromFeet = true;
                    settings.level = -.035f;
                }
                if (airborne)
                {
                    // Motor owns the entire arc. Extract Y from the pose and use the body
                    // centre on both sides of the apex so tucked feet cannot shift the origin.
                    settings.loopBlendPositionY = false;
                    settings.keepOriginalPositionY = false;
                    settings.heightFromFeet = false;
                    // Body-centred clips use the COM as origin. Restore this avatar's standing height.
                    settings.level = -1.05f;
                }
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                baked.Store(source, variant, clip);
            }
#endif
            // The movement state consumes these events in seconds, regardless of clip length.
            var events = key.events;
            foreach (var e in events) e.time = Mathf.Min(e.time + leadIn, clip.length - 0.01f);
            clip.events = events;
            preview[key] = clip;
            return true;
        }

        internal void UpdateGait(FrameCore.Pose state)
        {
            bool sprint = state == FrameCore.Pose.Sprinting;
            if (boost && sprint != boosting && (sprint || state == FrameCore.Pose.Running
                || state == FrameCore.Pose.Walking || state == FrameCore.Pose.Idle))
            {
                boosting = sprint;
                preview[runKey] = sprint ? boost : jog;
            }
        }

        internal void Toggle()
        {
            if (disposed || !animator || !player || !body) return;
            bool activate = animator.runtimeAnimatorController == original;
            if (!activate && !Active) return;
            // Do not replace a provider installed by another owner.
            if (!ReferenceEquals(player.GroundPreview, activate ? priorGround : ground)) return;
            body.enabled = activate;
            if (Hem) Hem.enabled = activate;
            if (Hair) Hair.enabled = activate;
            player.GroundPreview = activate ? ground : priorGround;
            animator.runtimeAnimatorController = activate ? preview : original;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            try
            {
                ground.CancelTurn();
                contact.Reset();
                blend.Reset();
                blend.EaseTransition(false, 0);
            }
            finally { ReleaseOwned(); }
        }

        private void ReleaseOwned()
        {
            if (ground != null && ground.Mixer) Object.Destroy(ground.Mixer.gameObject);
            if (ground != null && player && ReferenceEquals(player.GroundPreview, ground))
                player.GroundPreview = priorGround;
            if (Hem) { Hem.enabled = false; Object.Destroy(Hem); }
            if (Hair) { Hair.enabled = false; Object.Destroy(Hair); }
            if (body) { body.enabled = false; Object.Destroy(body); }
            if (ownsArt) Object.Destroy(Art);
            if (preview && animator && animator.runtimeAnimatorController == preview) animator.runtimeAnimatorController = original;
            Object.Destroy(preview);
            foreach (var clip in copies) Object.Destroy(clip);
        }
    }
}
