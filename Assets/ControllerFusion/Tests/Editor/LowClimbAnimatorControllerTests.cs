using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ControllerFusion.Tests
{
    public sealed class LowClimbAnimatorControllerTests
    {
        private const string ControllerPath =
            "Assets/ControllerFusion/Animations/Fusion_Locomotion.controller";

        [Test]
        public void Character_AnimationBindingsResolveEveryTraversalAndWallMotion()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/ControllerFusion/Samples/Prefabs/ControllerFusion_Player.prefab");
            var bindings = prefab.GetComponent<FusionTraversalPresentation>().AnimationProfile;
            Assert.That(bindings, Is.Not.Null);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            Assert.That(bindings.Layer, Is.InRange(0, controller.layers.Length - 1));
            Assert.That(controller.layers[bindings.Layer].iKPass, Is.True);
            foreach (string path in bindings.RequiredStates)
            {
                var parts = path.Split('.');
                Assert.That(parts[0], Is.EqualTo(controller.layers[bindings.Layer].name));
                var machine = controller.layers[bindings.Layer].stateMachine;
                foreach (string group in parts.Skip(1).Take(parts.Length - 2))
                {
                    machine = machine.stateMachines.Select(child => child.stateMachine)
                        .SingleOrDefault(child => child.name == group);
                    Assert.That(machine, Is.Not.Null, path);
                }
                Assert.That(machine.states.Any(child => child.state.name == parts.Last() &&
                    child.state.motion != null), Is.True, path);
            }
        }

        [TestCase("LowClimb", "Climb Low")]
        [TestCase("HighClimb", "Sprint To Wall Climb")]
        [TestCase("Vault", "Vault")]
        public void Controller_RegistersClimbRequestAndImmediateExits(string stateName, string clipName)
        {
            string request = stateName + "Request";
            AnimatorController controller =
                AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);

            Assert.That(controller, Is.Not.Null);

            var root = controller.layers[0].stateMachine;
            var traversal = root.stateMachines.Select(child => child.stateMachine)
                .SingleOrDefault(machine => machine.name == "Traversal");
            Assert.That(traversal, Is.Not.Null, "One-shot environment actions belong to Traversal");
            Assert.That(root.states, Is.Empty, "Root layer should organize action families");
            AnimatorState state = traversal.states
                .Select(child => child.state)
                .FirstOrDefault(candidate => candidate.name == stateName);

            Assert.That(state, Is.Not.Null);
            Assert.That(state.motion, Is.Not.Null);
            Assert.That(state.motion.name, Is.EqualTo(clipName));
            Assert.That(state.timeParameterActive, Is.False);
            Assert.That(controller.parameters.Any(parameter =>
                parameter.name == request &&
                parameter.type == AnimatorControllerParameterType.Bool), Is.True);
            AnimatorStateTransition entry = controller.layers[0].stateMachine.anyStateTransitions.Single(transition =>
                transition.destinationState == state && transition.conditions.Any(condition =>
                    condition.parameter == request));
            Assert.That(entry.hasExitTime, Is.False);
            Assert.That(entry.hasFixedDuration, Is.True);
            Assert.That(entry.duration, Is.LessThanOrEqualTo(0.03f));
            Assert.That(HasExit(state, "Idle", request, "Grounded"), Is.True);
            Assert.That(HasExit(state, "Falling Idle", request, "Airborne"), Is.True);
        }

        private static bool HasExit(AnimatorState state, string destination, string request, string posture)
        {
            return state.transitions.Any(transition => !transition.hasExitTime &&
                transition.destinationState?.name == destination &&
                transition.conditions.Any(condition =>
                    condition.parameter == request && condition.mode == AnimatorConditionMode.IfNot) &&
                transition.conditions.Any(condition =>
                    condition.parameter == posture && condition.mode == AnimatorConditionMode.If));
        }
    }
}
