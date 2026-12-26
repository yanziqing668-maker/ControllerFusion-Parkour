using UnityEngine;
using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace ControllerFusion.Samples
{
    // Only the Parkour scene asks for this library. Temporary copies belong to each player.
    public sealed class ParkourLibrary : ScriptableObject
    {
        [System.Serializable]
        private struct Entry
        {
            public string key;
            public Object source, asset;
        }
        [SerializeField] private List<Entry> entries = new List<Entry>();
        // The caller owns only an unsaved bake. Loaded assets can be shared by several players.
        internal static ParkourLibrary Open()
        {
            var asset = Resources.Load<ParkourLibrary>("ParkourBaked");
#if UNITY_EDITOR
            bool requested = SessionState.GetBool("ControllerFusion.BakeParkour", false);
            SessionState.SetBool("ControllerFusion.BakeParkour", false);
            if (!asset && requested)
            {
                asset = CreateInstance<ParkourLibrary>();
                asset.Baking = true;
            }
#endif
            if (!asset) throw new System.InvalidOperationException("Missing ParkourBaked library");
            return asset;
        }

        internal T Load<T>(string path) where T : Object
        {
            foreach (var e in entries)
                if (!e.source && e.key == path) return e.asset as T;
#if UNITY_EDITOR
            if (Baking)
            {
                var asset = AssetDatabase.LoadAssetAtPath<T>(path);
                entries.Add(new Entry { key = path, asset = asset });
                return asset;
            }
#endif
            return null;
        }

        internal AnimationClip Copy(AnimationClip source, string variant)
        {
#if UNITY_EDITOR
            if (Baking) return Instantiate(source);
#endif
            foreach (var e in entries)
                if (e.source == source && e.key == variant && e.asset)
                    return Instantiate((AnimationClip)e.asset);
            throw new System.InvalidOperationException($"Missing baked {variant} for {source.name}");
        }

#if UNITY_EDITOR
        [MenuItem("Controller Fusion/Bake missing Parkour library on next Play")]
        static void RequestBake()
        {
            if (Resources.Load<ParkourLibrary>("ParkourBaked"))
            {
                Debug.LogWarning("ParkourBaked already exists. Move it outside Resources before baking a replacement.");
                return;
            }
            SessionState.SetBool("ControllerFusion.BakeParkour", true);
        }
        internal bool Baking { get; private set; }
        internal void Store(AnimationClip source, string key, AnimationClip clip)
        {
            var copy = Instantiate(clip);
            try
            {
                copy.name = source.name + "_" + key;
                copy.hideFlags = HideFlags.None;
                entries.Add(new Entry { key = key, source = source, asset = copy });
            }
            catch
            {
                DestroyImmediate(copy);
                throw;
            }
        }
#endif
        internal void CommitBake()
        {
#if UNITY_EDITOR
            if (Baking)
            {
                const string path = "Assets/ControllerFusion/Resources/ParkourBaked.asset";
                if (!string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(path)))
                    throw new System.InvalidOperationException("Existing library at " + path);
                AssetDatabase.CreateAsset(this, path);
                foreach (var e in entries)
                    if (e.source) AssetDatabase.AddObjectToAsset(e.asset, this);
                EditorUtility.SetDirty(this);
                AssetDatabase.SaveAssetIfDirty(this);
            }
#endif
        }

        internal void Release()
        {
#if UNITY_EDITOR
            if (!Baking) return;
            Baking = false;
            foreach (var entry in entries)
                if (entry.source && entry.asset && !AssetDatabase.Contains(entry.asset))
                    DestroyImmediate(entry.asset);
            if (!AssetDatabase.Contains(this)) DestroyImmediate(this);
#endif
        }
    }
}
