using System;
using System.Collections.Generic;
using UnityEngine;

namespace ControllerFusion
{
    [Flags]
    public enum FusionAbility
    {
        None = 0,
        Movement = 1 << 0,
        Jump = 1 << 1,
        Dash = 1 << 2,
        LowClimb = 1 << 3,
        HighClimb = 1 << 4,
        Vault = 1 << 5,
        Hang = 1 << 6,
        WallRun = 1 << 7,
        WallKick = 1 << 8,
        Grapple = 1 << 9,
        Traversal = LowClimb | HighClimb | Vault | Hang,
        All = Movement | Jump | Dash | Traversal | WallRun | WallKick | Grapple
    }

    /// <summary>Admission policy only. Active actions keep their normal safe exit and Motor ownership.</summary>
    [Serializable]
    public sealed class FusionControl
    {
        [SerializeField] private FusionAbility disabled;
        private readonly List<Restriction> restrictions = new List<Restriction>();
        private FusionAbility blocked;

        public FusionAbility Disabled { get => disabled; set => disabled = value; }
        public bool Allows(FusionAbility required) => ((disabled | blocked) & required) == 0;
        internal bool AnyAllowed(FusionAbility choices) => (~(disabled | blocked) & choices) != 0;

        /// <summary>Acquire once on entry. Dispose on exit or OnDisable. Overlapping owners are independent.</summary>
        public IDisposable Block(FusionAbility abilities)
        {
            var restriction = new Restriction(this, abilities);
            restrictions.Add(restriction);
            blocked |= abilities;
            return restriction;
        }

        private void Release(Restriction restriction)
        {
            restrictions.Remove(restriction);
            blocked = FusionAbility.None;
            foreach (var remaining in restrictions)
                blocked |= remaining.Abilities;
        }

        private sealed class Restriction : IDisposable
        {
            private FusionControl owner;
            internal readonly FusionAbility Abilities;

            internal Restriction(FusionControl owner, FusionAbility abilities)
            {
                this.owner = owner;
                Abilities = abilities;
            }

            public void Dispose()
            {
                owner?.Release(this);
                owner = null;
            }
        }
    }
}
