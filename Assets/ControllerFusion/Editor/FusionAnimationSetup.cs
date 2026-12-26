using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ControllerFusion.Samples;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ControllerFusion.Editor
{
    /// <summary>Reuses the course assets without writing to the reference A/B assets.</summary>
    public static class FusionAnimationSetup
    {
        private const string Root = "Assets/ControllerFusion/Animations";
        private const string ControllerPath = Root + "/Fusion_Locomotion.controller";
        private const string PrefabPath = "Assets/ControllerFusion/Samples/Prefabs/ControllerFusion_Player.prefab";
        private const string LabPath = "Assets/ControllerFusion/Samples/Scenes/ControllerFusion_Lab.unity";

        [MenuItem("Controller Fusion/Build Animation and IK Sample")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before building assets.");
            if (EditorSceneManager.GetActiveScene().path != LabPath)
                throw new InvalidOperationException("Open ControllerFusion_Lab before building this sample.");

            if (!AssetDatabase.IsValidFolder(Root + "/Clips")) AssetDatabase.CreateFolder(Root, "Clips");
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) == null)
                AssetDatabase.CopyAsset(Root + "/Player_Baseline.controller", ControllerPath);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            var reference = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/ProjectReferences/Animator/TPS Animator Controller.controller");
            var baseline = AssetDatabase.LoadAssetAtPath<AnimatorController>(Root + "/Player_Baseline.controller");
            var originalStates = AllStates(baseline.layers[0].stateMachine).ToDictionary(s => s.name);
            var sourceTree = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(reference))
                .OfType<BlendTree>().Single(t => t.name == "站立姿态");
            var tree = AssetDatabase.LoadAllAssetsAtPath(ControllerPath).OfType<BlendTree>().FirstOrDefault();
            if (tree == null)
            {
                // Instantiate(BlendTree) clones editor-owned strong references on Unity 2022.
                // Copy its public tree data instead; child clip references are replaced below.
                tree = new BlendTree { blendType = sourceTree.blendType, useAutomaticThresholds = false };
                AssetDatabase.AddObjectToAsset(tree, controller);
            }
            tree.name = "B Standing - Speed x Turn";
            tree.blendParameter = FusionLocomotionPresentation.TurnParameter;
            tree.blendParameterY = FusionLocomotionPresentation.SpeedParameter;

            AddFloat(controller, FusionLocomotionPresentation.SpeedParameter, 0f);
            AddFloat(controller, FusionLocomotionPresentation.TurnParameter, 0f);
            AddFloat(controller, FusionLocomotionPresentation.RateParameter, 1f);
            AddFloat(controller, HumanoidFootIK.LeftContactParameter, 0f);
            AddFloat(controller, HumanoidFootIK.RightContactParameter, 0f);

            var copied = new Dictionary<AnimationClip, AnimationClip>();
            var speeds = new Dictionary<AnimationClip, float>();
            var calibration = new StringBuilder("# 脚接触曲线标定\n\n由 FusionAnimationSetup 在当前琴 Avatar 上以约 60 Hz 通过 Animator 求值采样脚踝相对根高度；包含镜像，按导入 cycleOffset 反向映射自定义曲线键时刻。\n" +
                "接触值在各脚最低高度 + 0.025 m 内为 1，+ 0.065 m 外为 0，中间平滑释放。低幅度待机为 1；空中/Dash/翻滚明确为 0。\n" +
                "B 原生速度为该 Avatar 上一个周期逐帧 deltaPosition 的水平路程/时长；走/跑行改为 1.125/5 m/s，各移动子片段 timeScale=行速度/该片段实测原生速度。\n" +
                "急转原生步幅较短，因此播放更快；这是保留 A 位移响应的首轮取舍，不能代替转弯轨迹和质感验收。Sprint 另乘实际速度/5。\n\n" +
                "| 片段 | 左脚高度范围 m | 右脚高度范围 m | 左/右接触均值 | B 原生 m/s | 来源 |\n| --- | --- | --- | --- | --- | --- |\n");

            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(PrefabPath);
            GameObject sampler = null;
            var sampleController = new AnimatorController();
            sampleController.AddLayer("Base Layer");
            var sampleMachine = sampleController.layers[0].stateMachine;
            var sampleState = sampleMachine.AddState("Sample");
            sampleMachine.defaultState = sampleState;
            try
            {
                sampler = Object.Instantiate(prefabRoot);
                sampler.name = "Fusion Contact Sampler";
                sampler.hideFlags = HideFlags.HideAndDontSave;
                sampler.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var samplerAnimator = sampler.GetComponent<Animator>();
                samplerAnimator.runtimeAnimatorController = sampleController;
                samplerAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                samplerAnimator.fireEvents = false;

                var children = sourceTree.children;
                for (int i = 0; i < children.Length; i++)
                {
                    var original = (AnimationClip)children[i].motion;
                    children[i].motion = CopyClip(original, "B", false, sampler, samplerAnimator, sampleState, copied, speeds, calibration);
                    if (children[i].position.y > 0.1f)
                    {
                        float referenceSpeed = children[i].position.y;
                        float physicalSpeed = referenceSpeed < 3f ? 1.125f : 5f;
                        children[i].timeScale *= physicalSpeed / Mathf.Max(0.1f, speeds[original]);
                        children[i].position = new Vector2(children[i].position.x, physicalSpeed);
                    }
                }
                tree.children = children;

                var states = AllStates(controller.layers[0].stateMachine).ToArray();
                var moving = AllMachines(controller.layers[0].stateMachine).Single(m => m.name == "Moving");
                var locomotion = moving.states.Select(s => s.state).Single(s => s.name == "Run" || s.name == "Locomotion");
                var obsolete = moving.states.Select(s => s.state).Where(s => s != locomotion).ToArray();
                foreach (var state in states)
                {
                    foreach (var transition in state.transitions)
                        if (obsolete.Contains(transition.destinationState)) transition.destinationState = locomotion;
                }
                foreach (var machine in AllMachines(controller.layers[0].stateMachine))
                {
                    foreach (var transition in machine.entryTransitions)
                        if (obsolete.Contains(transition.destinationState)) transition.destinationState = locomotion;
                }
                foreach (var transition in locomotion.transitions.ToArray())
                    if (transition.destinationState == locomotion) locomotion.RemoveTransition(transition);
                foreach (var state in obsolete) moving.RemoveState(state);
                moving.defaultState = locomotion;
                locomotion.name = "Locomotion";
                locomotion.motion = tree;
                locomotion.tag = "FootSupport";
                locomotion.speedParameter = FusionLocomotionPresentation.RateParameter;
                locomotion.speedParameterActive = true;

                foreach (var state in AllStates(controller.layers[0].stateMachine))
                {
                    if (state == locomotion) continue;
                    if (state.name == "Idle")
                    {
                        state.motion = tree;
                        state.tag = "FootSupport";
                        continue;
                    }
                    AnimatorState originalState;
                    if (!originalStates.TryGetValue(state.name, out originalState)) continue;
                    var clip = originalState.motion as AnimationClip;
                    if (clip == null) continue;
                    bool release = state.name == "Jump" || state.name == "Falling Idle" ||
                        state.name == "Dash" || state.name == "Sprinting Forward Roll";
                    state.motion = CopyClip(clip, "A", release, sampler, samplerAnimator, sampleState, copied, speeds, calibration);
                }
                var layers = controller.layers;
                layers[0].iKPass = true;
                controller.layers = layers;
                EditorUtility.SetDirty(tree);
                EditorUtility.SetDirty(controller);

                prefabRoot.GetComponent<Animator>().runtimeAnimatorController = controller;
                prefabRoot.GetComponent<Animator>().applyRootMotion = false;
                var ik = prefabRoot.GetComponent<HumanoidFootIK>();
                if (ik == null) ik = prefabRoot.AddComponent<HumanoidFootIK>();
                ik.GroundLayers = prefabRoot.GetComponent<ControllerFusionPlayer>().LayerData.GroundLayer;
                if (prefabRoot.GetComponent<FusionLocomotionPresentation>() == null)
                    prefabRoot.AddComponent<FusionLocomotionPresentation>();
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, PrefabPath);
            }
            finally
            {
                if (sampler != null) Object.DestroyImmediate(sampler);
                Object.DestroyImmediate(sampleState);
                Object.DestroyImmediate(sampleMachine);
                Object.DestroyImmediate(sampleController);
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }

            File.WriteAllText(Root + "/ContactCalibration.md", calibration.ToString(), new UTF8Encoding(false));
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(ControllerPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            AssetDatabase.Refresh();

            var host = Object.FindObjectOfType<ControllerFusionPlayer>();
            // Existing scene camera bindings remain instance overrides on this same Prefab instance.
            host.GetComponent<Animator>().runtimeAnimatorController = controller;
            PrefabUtility.RecordPrefabInstancePropertyModifications(host.GetComponent<Animator>());
            var overlay = Object.FindObjectOfType<FusionLabOverlay>();
            if (overlay == null) overlay = new GameObject("Fusion Lab Overlay").AddComponent<FusionLabOverlay>();
            var serializedOverlay = new SerializedObject(overlay);
            serializedOverlay.FindProperty("player").objectReferenceValue = host;
            serializedOverlay.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            Debug.Log("Fusion animation sample built: " + copied.Count + " independent clips, 15-child B standing tree, Humanoid foot IK and F1/F2 panel.");
        }

        private static AnimationClip CopyClip(AnimationClip original, string prefix, bool release,
            GameObject sampler, Animator animator, AnimatorState sampleState, Dictionary<AnimationClip, AnimationClip> copied,
            Dictionary<AnimationClip, float> speeds, StringBuilder report)
        {
            AnimationClip clip;
            if (copied.TryGetValue(original, out clip)) return clip;
            // Re-running the setup keeps the copied asset GUIDs and refreshes contact data.
            string safeName = string.Concat(original.name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            string path = Root + "/Clips/" + prefix + "_" + safeName + ".anim";
            clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = Object.Instantiate(original);
                AssetDatabase.CreateAsset(clip, path);
                // Defaults apply only to a newly created copy. Existing copies are user-calibrated.
                var poseSettings = AnimationUtility.GetAnimationClipSettings(clip);
                poseSettings.loopBlendOrientation = false;
                poseSettings.keepOriginalOrientation = false;
                poseSettings.orientationOffsetY = 0f;
                poseSettings.loopBlendPositionXZ = false;
                AnimationUtility.SetAnimationClipSettings(clip, poseSettings);
            }
            else if (clip != original)
            {
                var userSettings = AnimationUtility.GetAnimationClipSettings(clip);
                EditorUtility.CopySerialized(original, clip);
                AnimationUtility.SetAnimationClipSettings(clip, userSettings);
            }
            clip.name = Path.GetFileNameWithoutExtension(path);
            int count = Mathf.Max(16, Mathf.CeilToInt(clip.length * 60f));
            var left = new float[count + 1];
            var right = new float[count + 1];
            Transform leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            sampleState.motion = clip;
            animator.applyRootMotion = false;
            animator.Rebind();
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            for (int i = 0; i <= count; i++)
            {
                // Animator includes Humanoid mirror/retargeting. AnimationMode.SampleAnimationClip does not.
                // Animator also offsets custom parameter curves by cycleOffset: key them in clip time.
                float phase = (float)i / count - settings.cycleOffset;
                phase = clip.isLooping ? Mathf.Repeat(phase, 1f) : Mathf.Clamp01(phase);
                animator.Play("Sample", 0, phase);
                animator.Update(0.00001f);
                left[i] = sampler.transform.InverseTransformPoint(leftFoot.position).y;
                right[i] = sampler.transform.InverseTransformPoint(rightFoot.position).y;
            }
            float nativeSpeed = 0f;
            if (prefix == "B")
            {
                sampleState.motion = original;
                animator.applyRootMotion = true;
                animator.Rebind();
                animator.Play("Sample", 0, 0f);
                animator.Update(0f);
                for (int i = 0; i < count; i++)
                {
                    animator.Update(clip.length / count);
                    Vector3 delta = animator.deltaPosition;
                    delta.y = 0f;
                    nativeSpeed += delta.magnitude / clip.length;
                }
                animator.applyRootMotion = false;
            }
            speeds[original] = nativeSpeed;
            float leftMean, rightMean;
            AnimationCurve leftCurve = ContactCurve(left, clip.length, release, clip.isLooping, out leftMean);
            AnimationCurve rightCurve = ContactCurve(right, clip.length, release, clip.isLooping, out rightMean);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), HumanoidFootIK.LeftContactParameter), leftCurve);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), HumanoidFootIK.RightContactParameter), rightCurve);
            EditorUtility.SetDirty(clip);
            report.AppendFormat("| {0} | {1:F3}–{2:F3} | {3:F3}–{4:F3} | {5:F2}/{6:F2} | {7} | {8} |\n",
                prefix + "_" + original.name, left.Min(), left.Max(), right.Min(), right.Max(), leftMean, rightMean,
                prefix == "B" ? nativeSpeed.ToString("F3") : "—", AssetDatabase.GetAssetPath(original));
            copied.Add(original, clip);
            return clip;
        }

        private static AnimationCurve ContactCurve(float[] heights, float length, bool release, bool loop, out float mean)
        {
            float minimum = heights.Min();
            bool stationary = heights.Max() - minimum < 0.035f;
            var keys = new Keyframe[heights.Length];
            mean = 0f;
            for (int i = 0; i < keys.Length; i++)
            {
                float value = release ? 0f : stationary ? 1f :
                    1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(minimum + 0.025f, minimum + 0.065f, heights[i]));
                keys[i] = new Keyframe(length * i / (keys.Length - 1), value);
                mean += value / keys.Length;
            }
            if (loop) keys[keys.Length - 1].value = keys[0].value;
            var curve = new AnimationCurve(keys);
            curve.preWrapMode = curve.postWrapMode = loop ? WrapMode.Loop : WrapMode.ClampForever;
            for (int i = 0; i < keys.Length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
            }
            return curve;
        }

        private static void AddFloat(AnimatorController controller, string name, float value)
        {
            if (controller.parameters.Any(p => p.name == name)) return;
            controller.AddParameter(new AnimatorControllerParameter { name = name, type = AnimatorControllerParameterType.Float, defaultFloat = value });
        }

        private static IEnumerable<AnimatorStateMachine> AllMachines(AnimatorStateMachine machine)
        {
            yield return machine;
            foreach (var child in machine.stateMachines)
                foreach (var nested in AllMachines(child.stateMachine)) yield return nested;
        }

        private static IEnumerable<AnimatorState> AllStates(AnimatorStateMachine machine)
        {
            return AllMachines(machine).SelectMany(m => m.states.Select(s => s.state));
        }
    }
}
