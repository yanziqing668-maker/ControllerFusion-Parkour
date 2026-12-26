using UnityEngine;

namespace ControllerFusion
{
    [System.Serializable]
    public sealed class GrappleSettings
    {
        [Header("Targeting (metres)")]
        [Range(6, 60)] public float range = 36;
        [Range(1, 8)] public float minimumRise = 2.2f;
        [Range(1, 6)] public float minimumLength = 3;
        [Tooltip("Search above the view centre, in degrees. Zero requires a direct hit.")]
        [Range(0, 45)] public float aimAssist = 32;
        [Tooltip("Horizontal tolerance on either side of the reticle, in degrees.")]
        [Range(0, 20)] public float sideAssist = 11;

        [Header("Ground launch (m/s)")]
        [Range(0, 18)] public float forwardSpeed = 10.5f;
        [Range(0, 10)] public float liftSpeed = 5.6f;

        [Header("Swing")]
        [Tooltip("Initial pull toward the anchor, in metres per second squared.")]
        [Range(0, 40)] public float pullAcceleration = 16;
        [Range(0, 1)] public float pullSeconds = .38f;
        [Range(0, 18)] public float steeringAcceleration = 8;
        [Range(8, 35)] public float speedLimit = 23;
        [Range(0, 720)] public float turnDegreesPerSecond = 390;
    }
}
