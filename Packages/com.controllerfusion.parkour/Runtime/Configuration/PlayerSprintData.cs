using System;
using UnityEngine;

namespace ControllerFusion
{
    [Serializable]
    public class PlayerSprintData
    {
        [field: SerializeField][field: Range(1f, 3f)] public float SpeedModifier { get; private set; } = 1.7f;
        [field: SerializeField][field: Range(0f, 5f)] public float SprintContinueTimeBeforeRun { get; private set; } = 1f;
        [field: SerializeField][field: Range(0f, 2f)] public float RunContinueTimeBeforeWalk { get; private set; } = 0.5f;
    }
}
