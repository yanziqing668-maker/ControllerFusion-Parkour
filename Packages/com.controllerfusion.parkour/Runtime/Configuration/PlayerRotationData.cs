using UnityEngine;
using System;

namespace ControllerFusion
{
    [Serializable]
    public class PlayerRotationData
    {
        [field: SerializeField] public Vector3 TargetRotationReachTime {  get; private set; }
    }
}
