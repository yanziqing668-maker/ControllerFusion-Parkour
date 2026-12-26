using Cinemachine;
using UnityEngine;

namespace ControllerFusion.Samples
{
    // Only the presentation moves. Keep the authored POV and obstacle renderers intact.
    public sealed class SkylineClearance : CinemachineExtension
    {
        internal Renderer[] Overheads;
        internal Vector3 Runner;
        internal float Pitch, LowPass;

        protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam,
            CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
        {
            // Apply before FramingTransposer places the camera. Never write to POV input axes.
            if (stage==CinemachineCore.Stage.Aim && Pitch!=0)
            {
                float influence=1-Mathf.InverseLerp(28,60,Mathf.Abs(Mathf.DeltaAngle(0,state.RawOrientation.eulerAngles.x)));
                state.RawOrientation*=Quaternion.Euler(Pitch*influence,0,0);
            }
            if (stage != CinemachineCore.Stage.Finalize || Overheads == null) return;
            var eye = state.CorrectedPosition;
            foreach (var beam in Overheads)
            {
                if (!beam || !beam.gameObject.activeInHierarchy) continue;
                var bounds = beam.bounds;
                if (Runner.y >= bounds.min.y || (Runner-bounds.center).sqrMagnitude > 225) continue;
                // Horizontal distance from the beam footprint to the camera/runner segment.
                Vector3 start=eye, end=Runner;
                start.y=end.y=bounds.center.y;
                float distance=Mathf.Sqrt(Mathf.Min(bounds.SqrDistance(start),bounds.SqrDistance(end)));
                Vector3 path=end-start;
                if (bounds.IntersectRay(new Ray(start,path),out float hit) && hit<=path.magnitude)
                    distance=0;
                float weight=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.65f,5.2f,distance));
                if (weight<=0) continue;
                float safeHeight=bounds.min.y-.49f;
                state.PositionCorrection.y += weight*Mathf.Min(0,safeHeight-eye.y);
                Vector3 away = Vector3.ProjectOnPlane(eye-Runner,Vector3.up);
                float minimum=Mathf.Lerp(3.8f,2.12f,LowPass);
                if (away.magnitude < minimum)
                    state.PositionCorrection += away.normalized * ((minimum-away.magnitude)*weight);
                float pitch=Mathf.DeltaAngle(0,state.CorrectedOrientation.eulerAngles.x);
                state.OrientationCorrection *= Quaternion.Euler((Mathf.Lerp(4,1.5f,LowPass)-pitch)*weight,0,0);
                return;
            }
        }
    }
}
