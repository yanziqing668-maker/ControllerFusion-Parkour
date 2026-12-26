using System.Collections.Generic;
using UnityEngine;

namespace ControllerFusion.Samples
{
    public sealed partial class PreviewCourse
    {
        // Only immutable guide strips. Keep each route under its own activation root.
        private const float GuideCellSize = 128f;
        private readonly List<Mesh> guideMeshes = new List<Mesh>();
        private static readonly int BaseTint = Shader.PropertyToID("_BaseColor");
        private void BatchGuides(Transform parent)
        {
            var groups = new Dictionary<(Material,Color,Vector3Int),List<MeshRenderer>>();
            var props = new MaterialPropertyBlock();
            foreach (Transform child in parent)
            {
                switch (child.name)
                {
                    case "Line": case "Edge": case "Kick zone": case "Kick to bar":
                    case "Cross now": case "Flight edge": case "Center": case "Cue": break;
                    default: continue;
                }
                if (!child.TryGetComponent(out MeshRenderer source) || !source.enabled ||
                    !child.gameObject.activeSelf || !source.HasPropertyBlock()) continue;
                source.GetPropertyBlock(props);
                var key = (source.sharedMaterial,props.GetColor(BaseTint),Vector3Int.FloorToInt(child.localPosition/GuideCellSize));
                if (!groups.TryGetValue(key,out var parts)) groups.Add(key,parts=new List<MeshRenderer>());
                parts.Add(source);
            }
            foreach (var parts in groups.Values)
            {
                if (parts.Count < 2) continue;
                var instances = new CombineInstance[parts.Count];
                for (int i=0;i<parts.Count;i++)
                {
                    var part=parts[i];
                    instances[i].mesh=part.GetComponent<MeshFilter>().sharedMesh;
                    instances[i].transform=Matrix4x4.TRS(part.transform.localPosition,part.transform.localRotation,part.transform.localScale);
                }
                var mesh=new Mesh { name="Skyline guide batch" };
                mesh.CombineMeshes(instances);
                if (mesh.vertexCount==0) { Object.Destroy(mesh); continue; }
                guideMeshes.Add(mesh);
                mesh.UploadMeshData(true);
                var first=parts[0];
                var go=new GameObject(mesh.name) { layer=first.gameObject.layer };
                go.transform.SetParent(parent,false);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var output=go.AddComponent<MeshRenderer>();
                output.sharedMaterial=first.sharedMaterial;
                first.GetPropertyBlock(props);
                output.SetPropertyBlock(props);
                foreach(var part in parts) part.enabled=false;
            }
        }
    }
}
