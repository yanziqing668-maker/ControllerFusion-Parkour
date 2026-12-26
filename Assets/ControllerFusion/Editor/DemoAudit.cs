using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ControllerFusion.Samples.Editor
{
    internal static class DemoAudit
    {
        const string Scene = "Assets/ControllerFusion/Samples/Scenes/ControllerFusion_Parkour.unity";
        const string Menu = "Controller Fusion/工程检查/";

        [MenuItem(Menu + "设置演示构建入口")]
        static void SetEntry()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !AssetDatabase.LoadAssetAtPath<SceneAsset>(Scene))
                throw new InvalidOperationException("需要在编辑模式下确认演示场景存在");
            const string old = "Assets/ProjectReferences/Scenes/SampleScene.unity";
            var scenes = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(Scene, true) };
            foreach (var item in EditorBuildSettings.scenes)
                if (item.path != Scene)
                    scenes.Add(item.path == old ? new EditorBuildSettingsScene(old, false) : item);
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        [MenuItem(Menu + "导出场景和资源依赖")]
        static void Export()
        {
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(Scene)) throw new FileNotFoundException(Scene);
            var roots = AssetDatabase.GetAllAssetPaths().Where(p =>
                p.StartsWith("Assets/", StringComparison.Ordinal) && p.Contains("/Resources/") &&
                !p.Contains("/Editor/") && !AssetDatabase.IsValidFolder(p)).ToArray();
            var direct = new HashSet<string>(AssetDatabase.GetDependencies(Scene, true));
            var resources = new HashSet<string>(AssetDatabase.GetDependencies(roots, true));
            var keys = new HashSet<string>(roots);
            const string path = "Library/DemoDependencies.tsv";
            using (var file = new StreamWriter(path))
            {
                file.WriteLine("sceneClosure\tresourceRoot\tresourceClosure\tsourceBytes\tpath");
                foreach (var p in direct.Union(resources).OrderBy(v => v, StringComparer.Ordinal))
                {
                    var size = File.Exists(p) ? new FileInfo(p).Length : -1;
                    file.WriteLine($"{direct.Contains(p)}\t{keys.Contains(p)}\t{resources.Contains(p)}\t{size}\t{p}");
                }
            }
            Debug.Log($"依赖清单 {path}，场景闭包 {direct.Count}，Assets 下 Resources 入口 {roots.Length}。源文件大小仅供排查。");
        }
    }
}
