using System;
using UnityEngine;

namespace ControllerFusion
{
    [Serializable]
    public sealed class PlayerCapsuleColliderUtility
    {
        [field: SerializeField] public DefaultColliderData DefaultColliderData { get; private set; } = new DefaultColliderData();
        [field: SerializeField] public SlopeData SlopeData { get; private set; } = new SlopeData();
        [field: SerializeField] public PlayerTriggerColliderData TriggerColliderData { get; private set; } = new PlayerTriggerColliderData();
        public CapsuleColliderData CapsuleColliderData { get; private set; }

        public void Initialize(GameObject owner)
        {
            if (CapsuleColliderData != null)
                return;

            CapsuleColliderData = new CapsuleColliderData();
            CapsuleColliderData.Initialize(owner);
            TriggerColliderData.Initialize();
        }

        public void ApplyDimensions()
        {
            CapsuleCollider collider = CapsuleColliderData.Collider;
            float height = DefaultColliderData.Height * (1f - SlopeData.StepHeightPercentage);
            collider.radius = Mathf.Min(DefaultColliderData.Radius, height * 0.5f);
            collider.height = height;
            collider.center = Vector3.up * (DefaultColliderData.CenterY + (DefaultColliderData.Height - collider.height) * 0.5f);
            CapsuleColliderData.UpdateColliderData();
        }
    }
}
