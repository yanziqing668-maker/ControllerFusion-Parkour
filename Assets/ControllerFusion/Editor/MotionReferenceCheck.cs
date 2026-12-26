using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using MotionAudit;
using UnityEditor;
using UnityEngine;

namespace ControllerFusion.Samples.Editor
{
    internal static class MotionReferenceCheck
    {
        private const string Menu = "Controller Fusion/工程检查/检查动作库引用";
        private const string Controller = "Assets/ControllerFusion/Animations/Fusion_Locomotion.controller";
        private const string Input = "Library/B64/input";
        private const string Output = "Library/B64/report";

        [MenuItem(Menu, true)]
        private static bool CanCheck() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem(Menu)]
        internal static void Check()
        {
            var set = Resources.Load<MotionSet>("MotionSet");
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Controller);
            if (!set || set.slots == null || !controller || controller.animationClips.Length == 0)
            {
                Debug.LogError("缺少动作总库、槽位数组或正式动画控制器，未生成本次报告。");
                return;
            }

            // Preserve the slot order. A null entry must remain visible at its original index.
            var slots = new List<string> { "index\tid\tvalid\toriginal\tbaseline\tclip\tclipHuman\tclipSeconds\teventDelay" };
            for (int i = 0; i < set.slots.Length; i++)
            {
                var slot = set.slots[i];
                var clip = slot ? slot.clip : null;
                slots.Add(string.Join("\t", i.ToString(CultureInfo.InvariantCulture),
                    Field(slot ? slot.id : null), (slot && slot.Valid).ToString(),
                    Key(slot ? slot.original : null), Key(slot ? slot.baseline : null), Key(clip),
                    (clip && clip.humanMotion).ToString(), Number(clip ? clip.length : 0),
                    Number(slot ? slot.eventDelay : 0)));
            }
            var originals = new List<string> { "key\tname\thumanMotion" };
            foreach (var clip in controller.animationClips.Distinct())
            {
                if (!clip) throw new InvalidDataException("正式动画控制器中存在空片段。");
                originals.Add($"{Key(clip)}\t{Field(clip.name)}\t{clip.humanMotion}");
            }

            Directory.CreateDirectory(Input);
            File.WriteAllLines(Input + "/slots.tsv", slots);
            File.WriteAllLines(Input + "/controller.tsv", originals);
            File.WriteAllLines(Input + "/required.tsv", new[] { "id" }.Concat(MotionMigration.RequiredSlots()));
            var report = Report.Analyze(Input);
            report.Write(Output);
            string detail = $"动作库引用检查 · {set.slots.Length} 槽，{originals.Count - 1} 原片段，{report.Count} 条诊断。";
            if (report.ExitCode != 0) Debug.LogError(detail + Output + "/findings.csv", set);
            else if (report.Count > 0) Debug.LogWarning(detail + Output + "/findings.csv", set);
            else Debug.Log(detail + Output + "/coverage.csv", set);
        }

        private static string Number(float value) => value.ToString("R", CultureInfo.InvariantCulture);

        private static string Field(string value)
        {
            if (value == null) return "";
            if (value.Contains("\t") || value.Contains("\r") || value.Contains("\n"))
                throw new InvalidDataException("动作 ID 或片段名包含制表符或换行。");
            return value;
        }

        private static string Key(AnimationClip clip)
        {
            if (!clip) return "";
            if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(clip, out string guid, out long local))
                throw new InvalidDataException("无法读取片段标识 " + clip.name);
            return guid + ":" + local.ToString(CultureInfo.InvariantCulture);
        }
    }
}
