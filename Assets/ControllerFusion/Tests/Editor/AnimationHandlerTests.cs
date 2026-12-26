using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ControllerFusion.Tests
{
    public sealed class AnimationHandlerTests
    {
        private readonly List<Object> ownedObjects = new List<Object>();
        private Scene scene;

        [SetUp]
        public void SetUp()
        {
            scene = EditorSceneManager.NewPreviewScene();
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                for (int index = ownedObjects.Count - 1; index >= 0; index--)
                {
                    if (ownedObjects[index] != null)
                    {
                        Object.DestroyImmediate(ownedObjects[index]);
                    }
                }
            }
            finally
            {
                ownedObjects.Clear();
                ClosePreviewScene();
            }
        }

        [Test]
        public void DifferentCharacters_UseTheirOwnParameterBindings()
        {
            Animator first = CreateAnimator("FirstMoving");
            Animator second = CreateAnimator("SecondMoving");
            int firstHash = Animator.StringToHash("FirstMoving");
            int secondHash = Animator.StringToHash("SecondMoving");
            var firstHandler = new AnimationHandler(first,
                new Dictionary<AnimationFlag, int> { { AnimationFlag.Moving, firstHash } });
            var secondHandler = new AnimationHandler(second,
                new Dictionary<AnimationFlag, int> { { AnimationFlag.Moving, secondHash } });

            firstHandler.SetFlag(AnimationFlag.Moving, true);
            secondHandler.SetFlag(AnimationFlag.Moving, true);
            firstHandler.SetFlag(AnimationFlag.Moving, false);

            Assert.That(first.GetBool(firstHash), Is.False);
            Assert.That(second.GetBool(secondHash), Is.True);
        }

        [Test]
        public void SettingFalse_RevokesAPreviouslyEnabledFlag()
        {
            Animator animator = CreateAnimator("IsLanding");
            int hash = Animator.StringToHash("IsLanding");
            var handler = new AnimationHandler(animator,
                new Dictionary<AnimationFlag, int> { { AnimationFlag.Landing, hash } });

            handler.SetFlag(AnimationFlag.Landing, true);
            Assert.That(animator.GetBool(hash), Is.True);

            handler.SetFlag(AnimationFlag.Landing, false);

            Assert.That(animator.GetBool(hash), Is.False);
        }

        [Test]
        public void CallerChangingBindings_DoesNotChangeAnExistingHandler()
        {
            Animator animator = CreateAnimator("OriginalMoving", "ReplacementMoving");
            int originalHash = Animator.StringToHash("OriginalMoving");
            int replacementHash = Animator.StringToHash("ReplacementMoving");
            var bindings = new Dictionary<AnimationFlag, int> { { AnimationFlag.Moving, originalHash } };
            var handler = new AnimationHandler(animator, bindings);

            bindings[AnimationFlag.Moving] = replacementHash;
            handler.SetFlag(AnimationFlag.Moving, true);

            Assert.That(animator.GetBool(originalHash), Is.True);
            Assert.That(animator.GetBool(replacementHash), Is.False);
        }

        private Animator CreateAnimator(params string[] boolParameters)
        {
            var controller = new AnimatorController();
            ownedObjects.Add(controller);
            controller.AddLayer("Base Layer");
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            ownedObjects.Add(machine);
            AnimatorState idle = machine.AddState("Idle");
            ownedObjects.Add(idle);
            machine.defaultState = idle;
            foreach (string parameter in boolParameters)
            {
                controller.AddParameter(parameter, AnimatorControllerParameterType.Bool);
            }

            GameObject owner = EditorUtility.CreateGameObjectWithHideFlags("Animation handler test character",
                HideFlags.HideAndDontSave);
            ownedObjects.Add(owner);
            SceneManager.MoveGameObjectToScene(owner, scene);
            Animator animator = owner.AddComponent<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.runtimeAnimatorController = controller;
            animator.Rebind();
            animator.Update(0f);
            return animator;
        }

        private void ClosePreviewScene()
        {
            try
            {
                if (scene.IsValid())
                {
                    EditorSceneManager.ClosePreviewScene(scene);
                }
            }
            finally
            {
                scene = default;
            }
        }
    }
}
