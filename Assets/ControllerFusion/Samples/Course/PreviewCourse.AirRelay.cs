using UnityEngine;

namespace ControllerFusion.Samples
{
    public sealed partial class PreviewCourse
    {
        private bool OnSecondArc(Vector3 local) =>
            Vector3.Dot(local - insideArc.Surface.KickTarget.transform.localPosition, Heading(bridgeYaw)) >= 0;

        private void GuideRibbon(Vector3 local, bool running)
        {
            bool second = OnSecondArc(local);
            var arc=second ? outsideArc : insideArc;
            float exit=second ? finishYaw : bridgeYaw;
            float approach=second ? bridgeYaw : 0;
            float along=Vector3.Dot(local-arc.Point(0),Heading(approach));
            float progress = arc.Progress(local);
            float tangent = arc.StartYaw + arc.Sign * arc.Degrees * progress;
            view.Follow(new ArcSample(ArcSection.Ribbon, approach, tangent, exit, along, progress, second, running));
        }
    }
}
