using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ControllerFusion.Editor
{
    public static class ControllerFusionSetup
    {
        private const string RuntimePath = "Packages/com.controllerfusion.parkour/Runtime/";
        private const string TriggerPath =
            "<ColliderUtility>k__BackingField.<TriggerColliderData>k__BackingField.<GroundCheckCollider>k__BackingField";

        [MenuItem("Controller Fusion/Configure Selected Character")]
        public static void ConfigureSelected()
        {
            var root = Selection.activeGameObject;
            var animator = root != null ? root.GetComponent<Animator>() : null;
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                Debug.LogWarning("Select a character root with an Animator Controller assigned.");
                return;
            }

            Undo.SetCurrentGroupName("Configure ControllerFusion character");
            var body = root.GetComponent<Rigidbody>();
            var player = GetOrAdd<ControllerFusionPlayer>(root);
            if (body == null)
            {
                body = root.GetComponent<Rigidbody>();
                Undo.RecordObject(body, "Configure character Rigidbody");
                body.constraints = RigidbodyConstraints.FreezeRotation;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.Continuous;
            }

            var input = new SerializedObject(root.GetComponent<FusionInput>());
            if (input.FindProperty("initialSource").objectReferenceValue == null)
                SetDefault(input, "actionsAsset", RuntimePath + "Input/FusionPlayerActions.inputactions");
            input.ApplyModifiedProperties();

            var host = new SerializedObject(player);
            SetDefault(host, "<Data>k__BackingField", RuntimePath + "Configuration/FusionMovement_Default.asset");
            SetDefault(host, "<LowClimb>k__BackingField", RuntimePath + "Traversal/LowClimb_Default.asset");
            var trigger = host.FindProperty(TriggerPath);
            if (trigger.objectReferenceValue == null)
            {
                var child = new GameObject("Ground Check");
                Undo.RegisterCreatedObjectUndo(child, "Create ground check");
                Undo.SetTransformParent(child.transform, root.transform, "Attach ground check");
                child.transform.localPosition = Vector3.zero;
                child.transform.localRotation = Quaternion.identity;
                child.transform.localScale = Vector3.one;
                var box = Undo.AddComponent<BoxCollider>(child);
                box.isTrigger = true;
                box.center = Vector3.up * 0.1f;
                box.size = new Vector3(0.25f, 0.2f, 0.25f);
                trigger.objectReferenceValue = box;
            }
            host.ApplyModifiedProperties();

            GetOrAdd<FusionAnimationEventBridge>(root);
            var presentation = new SerializedObject(GetOrAdd<FusionTraversalPresentation>(root));
            SetDefault(presentation, "animationProfile", RuntimePath + "Animation/TraversalAnimation_Default.asset");
            presentation.ApplyModifiedProperties();
            GetOrAdd<FusionLocomotionPresentation>(root);
            var footIK = new SerializedObject(root.GetComponent<HumanoidFootIK>());
            if (footIK.FindProperty("groundLayers").intValue == 0)
                footIK.FindProperty("groundLayers").intValue = player.LayerData.GroundLayer.value;
            footIK.ApplyModifiedProperties();
            ValidateSelected();
        }

        [MenuItem("Controller Fusion/Validate Selected Character")]
        public static void ValidateSelected()
        {
            var root = Selection.activeGameObject;
            var player = root != null ? root.GetComponent<ControllerFusionPlayer>() : null;
            if (player == null)
            {
                Debug.LogWarning("Select a ControllerFusion character root.");
                return;
            }

            var issues = new List<string>();
            var input = root.GetComponent<FusionInput>();
            var settings = input != null ? new SerializedObject(input) : null;
            var source = settings?.FindProperty("initialSource").objectReferenceValue;
            if (source != null && !(source is IFusionInputSource))
                issues.Add("Initial source must implement IFusionInputSource");
            if (source == null)
            {
                var asset = settings?.FindProperty("actionsAsset").objectReferenceValue as InputActionAsset;
                var map = asset != null ? asset.FindActionMap("Player") : null;
                foreach (string name in new[] { "Movement", "Walk Toggle", "Look", "Dash", "Sprint", "Jump", "Traverse" })
                    if (map?.FindAction(name) == null)
                        issues.Add("Missing Player action " + name);
            }

            if (player.Data == null)
                issues.Add("Assign a movement profile");
            if (player.ColliderUtility?.TriggerColliderData?.GroundCheckCollider?.isTrigger != true)
                issues.Add("Assign the child ground trigger");
            if (player.LayerData == null || player.LayerData.GroundLayer.value == 0)
                issues.Add("Select a Ground Layer mask");
            if (root.GetComponent<FusionAnimationEventBridge>() == null)
                issues.Add("Add FusionAnimationEventBridge to the Animator GameObject");
            var footIK = root.GetComponent<HumanoidFootIK>();
            if (footIK == null || footIK.GroundLayers.value == 0)
                issues.Add("Configure HumanoidFootIK Ground Layers for foot support");
            var animator = root.GetComponent<Animator>();
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman || !animator.avatar.isValid)
                issues.Add("Assign a valid Humanoid Avatar on the character Animator");
            var traversal = root.GetComponent<FusionTraversalPresentation>();
            if (player.LowClimb != null && (traversal == null || traversal.AnimationProfile == null))
                issues.Add("Assign a Traversal Animation Profile on FusionTraversalPresentation");
            ValidateAnimator(root.GetComponent<Animator>(), traversal?.AnimationProfile, issues);

            if (issues.Count == 0)
                Debug.Log("ControllerFusion character setup passed.", player);
            else
                Debug.LogWarning("ControllerFusion setup\n- " + string.Join("\n- ", issues), player);
        }

        private static void ValidateAnimator(Animator animator, FusionTraversalAnimationProfile traversal, List<string> issues)
        {
            RuntimeAnimatorController controller = animator != null ? animator.runtimeAnimatorController : null;
            while (controller is AnimatorOverrideController overrides)
                controller = overrides.runtimeAnimatorController;

            if (!(controller is AnimatorController graph) || graph.layers.Length == 0)
            {
                issues.Add("Assign an Animator Controller with a base layer");
                return;
            }

            var parameters = graph.parameters.ToDictionary(p => p.name, p => p.type);
            void RequireParameters(AnimatorControllerParameterType type, params string[] names)
            {
                foreach (string name in names)
                    if (!parameters.TryGetValue(name, out var actual) || actual != type)
                        issues.Add("Missing " + type + " Animator parameter " + name);
            }

            RequireParameters(AnimatorControllerParameterType.Float, "PlanarSpeed", "TurnRadians", "GaitRate",
                "FootContactL", "FootContactR");
            RequireParameters(AnimatorControllerParameterType.Int, "WallAction");
            if (traversal == null)
                return;

            RequireParameters(AnimatorControllerParameterType.Bool, traversal.LowClimbRequest,
                traversal.HighClimbRequest, traversal.VaultRequest);
            if (traversal.Layer < 0 || traversal.Layer >= graph.layers.Length)
            {
                issues.Add("Traversal Animator layer is out of range");
                return;
            }
            var layer = graph.layers[traversal.Layer];
            if (!layer.iKPass)
                issues.Add("Enable IK Pass on the traversal Animator layer");
            var states = new HashSet<string>();
            CollectMotionPaths(layer.stateMachine, layer.name, states);
            foreach (string path in traversal.RequiredStates)
                if (!states.Contains(path))
                    issues.Add("Missing traversal Animator motion " + path);
        }

        private static void CollectMotionPaths(AnimatorStateMachine machine, string prefix, HashSet<string> states)
        {
            foreach (var child in machine.states)
                if (child.state.motion != null)
                    states.Add(prefix + "." + child.state.name);
            foreach (var child in machine.stateMachines)
                CollectMotionPaths(child.stateMachine, prefix + "." + child.stateMachine.name, states);
        }

        private static T GetOrAdd<T>(GameObject root) where T : Component
        {
            var component = root.GetComponent<T>();
            return component != null ? component : Undo.AddComponent<T>(root);
        }

        private static void SetDefault(SerializedObject target, string field, string path)
        {
            var property = target.FindProperty(field);
            if (property.objectReferenceValue == null)
                property.objectReferenceValue = AssetDatabase.LoadMainAssetAtPath(path);
        }
    }
}
