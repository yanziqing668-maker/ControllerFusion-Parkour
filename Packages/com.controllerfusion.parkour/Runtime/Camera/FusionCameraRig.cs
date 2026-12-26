using UnityEngine;

namespace ControllerFusion
{
    /// <summary>Optional camera adapter. The character reads movement orientation independently.</summary>
    public abstract class FusionCameraRig : MonoBehaviour
    {
        public abstract void EnableRecentering(float waitTime, float recenteringTime,
            float baseMovementSpeed, float movementSpeed);

        public abstract void DisableRecentering();
    }
}
