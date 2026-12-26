using System.Collections.Generic;
using UnityEngine;

namespace ControllerFusion
{
    /// <summary>Animator bindings for traversal. Duplicate this asset to adapt another controller.</summary>
    [CreateAssetMenu(menuName = "Controller Fusion/Traversal Animation Profile")]
    public sealed class FusionTraversalAnimationProfile : ScriptableObject
    {
        [SerializeField, Min(0)] private int layer;
        [Header("One-shot actions (full Animator paths)")]
        [SerializeField] private string lowClimb = "Base Layer.Traversal.LowClimb";
        [SerializeField] private string highClimb = "Base Layer.Traversal.HighClimb";
        [SerializeField] private string vault = "Base Layer.Traversal.Vault";
        [Header("Boolean requests")]
        [SerializeField] private string lowClimbRequest = "LowClimbRequest";
        [SerializeField] private string highClimbRequest = "HighClimbRequest";
        [SerializeField] private string vaultRequest = "VaultRequest";
        [Header("Hanging and exits")]
        [SerializeField] private string hangGroup = "Base Layer.Hang";
        [SerializeField] private string wallGroup = "Base Layer.Wall";
        [SerializeField] private string groundedExit = "Base Layer.Grounded.Idle";
        [SerializeField] private string airborneExit = "Base Layer.Airborne.Falling Idle";

        public int Layer => layer;
        public string LowClimb => lowClimb;
        public string HighClimb => highClimb;
        public string Vault => vault;
        public string LowClimbRequest => lowClimbRequest;
        public string HighClimbRequest => highClimbRequest;
        public string VaultRequest => vaultRequest;
        public string GroundedExit => groundedExit;
        public string AirborneExit => airborneExit;
        // Rise uses the sample pose overlay, not a state in the Hang group.
        internal static readonly IReadOnlyList<HangPhase> HangPhases = new[]
        {
            HangPhase.Catch, HangPhase.Idle, HangPhase.Left, HangPhase.Right,
            HangPhase.Drop, HangPhase.Backflip, HangPhase.PullUp
        };
        public string HangState(string phase) => hangGroup + "." + phase;

        public IEnumerable<string> RequiredStates
        {
            get
            {
                yield return lowClimb;
                yield return highClimb;
                yield return vault;
                yield return groundedExit;
                yield return airborneExit;
                foreach (var phase in HangPhases)
                    yield return HangState(phase.ToString());
                foreach (string action in new[] { "Run Left", "Run Right", "Jump Left", "Jump Right" })
                    yield return wallGroup + "." + action;
            }
        }
    }
}
