using System;
using System.Collections.Generic;
using UnityEngine;

namespace ControllerFusion
{
    /// <summary>Binds semantic flags to one character's Animator parameters.</summary>
    public sealed class AnimationHandler
    {
        private readonly Animator animator;
        private readonly Dictionary<AnimationFlag, int> bindings;

        public AnimationHandler(Animator animator, IReadOnlyDictionary<AnimationFlag, int> bindings)
        {
            if (animator == null)
            {
                throw new ArgumentNullException(nameof(animator));
            }
            if (bindings == null)
            {
                throw new ArgumentNullException(nameof(bindings));
            }

            this.animator = animator;
            this.bindings = new Dictionary<AnimationFlag, int>(bindings.Count);
            foreach (KeyValuePair<AnimationFlag, int> binding in bindings)
            {
                this.bindings.Add(binding.Key, binding.Value);
            }
        }

        public void SetFlag(AnimationFlag flag, bool value)
        {
            animator.SetBool(bindings[flag], value);
        }

        public bool IsInTransition(int layerIndex = 0)
        {
            return animator.IsInTransition(layerIndex);
        }
    }
}
