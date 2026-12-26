using System;
using UnityEngine;

namespace ControllerFusion
{
    [Serializable]
    public class PlayerTriggerColliderData
    {
        [field: SerializeField]public BoxCollider GroundCheckCollider { get; private set; }

        public Vector3 GroundCheckColliderExtents { get; private set; }

        public void Initialize()
        {
            GroundCheckColliderExtents = GroundCheckCollider.bounds.extents;
        }
    }
}
