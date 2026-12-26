using UnityEngine;
using UnityEngine.Rendering;

namespace ControllerFusion.Samples
{
    // The marker and line share one renderer. They consume the gameplay result
    // after IK, so a cast always ends at the same point the Motor is using.
    internal sealed class GrappleLine : System.IDisposable
    {
        private readonly ControllerFusionPlayer player;
        private readonly Transform wrist;
        private readonly GrappleStyle style;
        private readonly Material material;
        private readonly LineRenderer line;
        private float age;

        internal GrappleLine(ControllerFusionPlayer player, Animator animator, GrappleStyle style)
        {
            this.player = player;
            this.style = style;
            wrist = animator.GetBoneTransform(HumanBodyBones.RightHand);
            var shader = Resources.Load<Shader>("Effects/Grapple");
            if (!shader || !shader.isSupported) return;
            material = new Material(shader);
            var go = new GameObject("Grapple line");
            go.transform.SetParent(player.transform, false);
            line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.useWorldSpace = true;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.numCornerVertices = 2;
            line.enabled = false;
        }

        internal void Draw()
        {
            if (!line) return;
            var view = player.MainCameraTransform;
            Vector3? anchor = player.GrappleAnchor;
            var target = anchor ?? player.GrappleTarget;
            line.enabled = player.isActiveAndEnabled && view && target.HasValue;
            if (!line.enabled) { age = 0; return; }
            var point = target.Value;
            line.startColor = line.endColor = style.tint;
            if (!anchor.HasValue)
            {
                age = 0;
                float scale = Vector3.Distance(view.position, point) * .017f;
                point += (view.position - point).normalized * scale;
                line.loop = true;
                line.positionCount = 4;
                line.startWidth = line.endWidth = scale * .38f;
                line.SetPosition(0, point + view.up * scale);
                line.SetPosition(1, point + view.right * scale);
                line.SetPosition(2, point - view.up * scale);
                line.SetPosition(3, point - view.right * scale);
                return;
            }

            age += Time.deltaTime;
            float cast = Mathf.Clamp01(age / Mathf.Max(style.reachTime, .01f));
            var start = wrist ? wrist.position : player.transform.position + Vector3.up;
            line.loop = false;
            line.positionCount = 3;
            line.startWidth = style.width;
            line.endWidth = Mathf.Max(style.width, Vector3.Distance(start, point) * .0055f);
            line.SetPosition(0, start);
            line.SetPosition(1, Vector3.Lerp(start, point, cast * .5f) - Vector3.up * (.25f * (1 - cast)));
            line.SetPosition(2, Vector3.Lerp(start, point, cast));
        }

        public void Dispose()
        {
            if (line) Object.Destroy(line.gameObject);
            if (material) Object.Destroy(material);
        }
    }
}
