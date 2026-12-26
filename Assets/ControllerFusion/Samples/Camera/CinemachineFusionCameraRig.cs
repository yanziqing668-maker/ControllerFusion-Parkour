using Cinemachine;
using UnityEngine;

namespace ControllerFusion.Samples
{
    // Apply this frame's ShotPush after WallRunFeedback.Update (30), including F5 resets.
    [DefaultExecutionOrder(40)]
    [RequireComponent(typeof(CinemachineVirtualCamera), typeof(CinemachineInputProvider))]
    public sealed class CinemachineFusionCameraRig : FusionCameraRig
    {
        [SerializeField] private float defaultHorizontalWaitTime;
        [SerializeField] private float defaultHorizontalRecenteringTime = 4f;
        [SerializeField, Range(0f, 10f)] private float defaultDistance = 6f;
        [SerializeField, Range(0f, 10f)] private float minDistance = 1f;
        [SerializeField, Range(0f, 10f)] private float maxDistance = 6f;
        [SerializeField, Range(0f, 10f)] private float smoothing = 4f;
        [SerializeField, Range(0f, 10f)] private float zoomSensitivity = 1f;

        private CinemachinePOV pov;
        private CinemachineFramingTransposer framing;
        private CinemachineInputProvider inputProvider;
        private float targetDistance;
        internal float ShotPush { get; set; }
        internal void TurnPracticeView(float degrees)
        {
            if (pov) pov.m_HorizontalAxis.Value += degrees;
        }

        internal void AlignPracticeView(float? pitch)
        {
            if (!pov) return;
            DisableRecentering();
            pov.m_HorizontalRecentering.CancelRecentering();
            pov.m_HorizontalAxis.Reset();
            pov.m_HorizontalAxis.Value = 0;
            if (pitch.HasValue)
            {
                pov.m_VerticalRecentering.CancelRecentering();
                pov.m_VerticalAxis.Reset();
                pov.m_VerticalAxis.Value = pitch.Value;
            }
            GetComponent<CinemachineVirtualCamera>().PreviousStateIsValid = false;
        }

        // Preview framing changes only the initial zoom. Scrolling remains available.
        internal void FrameParkourPreview()
        {
            if (!framing) return;
            targetDistance = Mathf.Clamp(Mathf.Min(defaultDistance, 4.25f), minDistance, maxDistance);
            framing.m_CameraDistance = targetDistance;
        }

        private void Awake()
        {
            var camera = GetComponent<CinemachineVirtualCamera>();
            pov = camera.GetCinemachineComponent<CinemachinePOV>();
            framing = camera.GetCinemachineComponent<CinemachineFramingTransposer>();
            inputProvider = GetComponent<CinemachineInputProvider>();
            targetDistance = defaultDistance;
        }

        private void Update()
        {
            if (framing == null)
                return;

            targetDistance = Mathf.Clamp(targetDistance + inputProvider.GetAxisValue(2) * zoomSensitivity,
                minDistance, maxDistance);
            float distance = Mathf.Clamp(targetDistance-ShotPush,minDistance,maxDistance);
            framing.m_CameraDistance = Mathf.Lerp(framing.m_CameraDistance, distance,
                ShotPush != 0 ? 1-Mathf.Exp(-13*Time.deltaTime) : smoothing * Time.deltaTime);
        }

        public override void EnableRecentering(float waitTime, float recenteringTime,
            float baseMovementSpeed, float movementSpeed)
        {
            if (pov == null)
                return;

            pov.m_HorizontalRecentering.m_enabled = true;
            pov.m_HorizontalRecentering.CancelRecentering();
            pov.m_HorizontalRecentering.m_WaitTime = waitTime < 0f ? defaultHorizontalWaitTime : waitTime;
            float duration = recenteringTime < 0f ? defaultHorizontalRecenteringTime : recenteringTime;
            pov.m_HorizontalRecentering.m_RecenteringTime = duration * baseMovementSpeed / movementSpeed;
        }

        public override void DisableRecentering()
        {
            if (pov != null)
                pov.m_HorizontalRecentering.m_enabled = false;
        }
    }
}
