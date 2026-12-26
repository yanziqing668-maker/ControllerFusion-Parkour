using System;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;

namespace ControllerFusion.Samples.Editor
{
    internal sealed class ParkourResources : EditorWindow
    {
        private const string Root = "Assets/ControllerFusion/";
        private const string Runtime = "Packages/com.controllerfusion.parkour/Runtime/";
        private const string Guide = Root + "00_资源导航.txt";

        private static readonly (string group, string label, string path)[] Entries =
        {
            ("常用", "正式跑酷场景", Root + "Samples/Scenes/ControllerFusion_Parkour.unity"),
            ("常用", "赛道布局 · 障碍 / 提示 / 自动转向", Root + "Resources/SkylineProfile.asset"),
            ("常用", "赛道规则 · 起跑 / 跌落 / 冲线", Root + "Resources/CircuitProfile.asset"),
            ("常用", "角色预制体", Root + "Samples/Prefabs/ControllerFusion_Player.prefab"),
            ("常用", "运动参数 · 跑跳 / 横杆 / 竖杆 / 钩索", Runtime + "Configuration/FusionMovement_Default.asset"),
            ("常用", "动作总库 · 动作 / 镜头", Root + "Resources/MotionSet.asset"),
            ("常用", "动作表现 · 冲刺 / 墙跑 / 换墙 / 接杆 / 钩索", Root + "Resources/MotionArt.asset"),
            ("常用", "Animator 状态机", Root + "Animations/Fusion_Locomotion.controller"),

            ("动作与镜头", "起跳选择", Root + "Resources/JumpPalette.asset"),
            ("动作与镜头", "落地选择", Root + "Resources/LandingPalette.asset"),
            ("动作与镜头", "落地动作参数", Root + "Configs/Landing"),
            ("动作与镜头", "滑铲镜头", Root + "Resources/SlideLens.asset"),
            ("动作与镜头", "混合与过渡", Root + "Configs/FlowProfile.asset"),
            ("动作与镜头", "空中与离墙片段", Root + "Resources/AirClips"),
            ("动作与镜头", "握杆接触数据", Root + "Resources/BarKick.json"),
            ("动作与镜头", "基础动画片段", Root + "Animations/Clips"),
            ("动作与镜头", "烘焙动作库 · 勿重烘", Root + "Resources/ParkourBaked.asset"),

            ("美术与声音", "角色模型 · 引用资源", "Assets/ProjectReferences/Genshin_Try/琴/Jin.fbx"),
            ("美术与声音", "角色材质", "Assets/ProjectReferences/Genshin_Try/琴/material"),
            ("美术与声音", "角色贴图", "Assets/ProjectReferences/Genshin_Try/琴/Texture"),
            ("美术与声音", "城市模型", Root + "Resources/City/SkylineShell.fbx"),
            ("美术与声音", "城市着色器", Root + "Resources/City/Skyline.shader"),
            ("美术与声音", "速度线 / 模糊 / 火花", Root + "Resources/Effects"),
            ("美术与声音", "脚步 / 风声 / 抓杆音效", Root + "Resources/SkylineAudio"),
            ("美术与声音", "原始动作包", Root + "Animations/CLazyRunnerActionAnimPack/Animations"),

            ("代码", "模块初始化 · 会话与释放", Root + "Samples/Bootstrap/ParkourSession.cs"),
            ("代码", "动画资源 · 生命周期", Root + "Samples/Animation/Playback/MotionSession.cs"),
            ("代码", "动画播放 · 姿态选择", Root + "Samples/Animation/Playback/WallClipPreview.cs"),
            ("代码", "贴墙手臂 IK", Root + "Samples/Animation/Playback/WallContactPose.cs"),
            ("代码", "完整赛道 · 运行时生成", Root + "Samples/Course/PreviewCourse.Circuit.cs"),
            ("代码", "长弧墙与接力", Root + "Samples/Course/PreviewCourse.Spire.cs"),
            ("代码", "按键与练习路线", Root + "Samples/Debug/PracticeShortcuts.cs"),
            ("代码", "动作播放与接触", Root + "Samples/Animation/Playback"),
            ("代码", "动作库与配置定义", Root + "Samples/Animation/Library"),
            ("代码", "相机控制", Root + "Samples/Camera"),
            ("代码", "特效与声音控制", Root + "Samples/Effects/SkylineEffects.cs"),
            ("代码", "角色状态机", Runtime + "Character/States"),
            ("代码", "刚体运动", Runtime + "Motion/RigidbodyMotor.cs"),
            ("代码", "自动化测试", Root + "Tests/Editor"),

            ("实验与历史", "旧实验场景", Root + "Samples/Scenes/ControllerFusion_Lab.unity"),
            ("实验与历史", "历史报告与旧压缩包", Root + "Archive")
        };

        private Vector2 scroll;
        private string search = "";
        private UnityEngine.Object[] targets;

        [MenuItem("Controller Fusion/资源导航", false, 1)]
        internal static void ShowGuide()
        {
            var window = GetWindow<ParkourResources>("跑酷资源导航");
            window.minSize = new Vector2(380, 360);
            window.Show();
        }

        [OnOpenAsset(0)]
        private static bool OpenGuide(int instanceId, int line)
        {
            if (AssetDatabase.GetAssetPath(instanceId) != Guide) return false;
            ShowGuide();
            return true;
        }

        private void OnProjectChange() { targets = null; Repaint(); }

        private void OnGUI()
        {
            if (targets == null)
            {
                targets = new UnityEngine.Object[Entries.Length];
                for (int i = 0; i < Entries.Length; i++)
                    targets[i] = AssetDatabase.LoadMainAssetAtPath(Entries[i].path);
            }
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("ControllerFusion   /   高速跑酷", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("播放后按 I 开始全程，F12 练习空中段，F7 返回。", EditorStyles.wordWrappedMiniLabel);
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("搜索", EditorStyles.miniLabel, GUILayout.Width(30));
                var query = GUILayout.TextField(search, EditorStyles.toolbarSearchField);
                if (GUILayout.Button("清空", EditorStyles.toolbarButton, GUILayout.Width(44))) query = "";
                if (query != search) { search = query; scroll = Vector2.zero; }
            }
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                if (GUILayout.Button("检查动作库引用", EditorStyles.miniButton))
                    MotionReferenceCheck.Check();
            scroll = EditorGUILayout.BeginScrollView(scroll);
            string group = null;
            for (int i = 0; i < Entries.Length; i++)
            {
                var item = Entries[i];
                if (search.Length > 0 && !Matches(item.group) && !Matches(item.label) && !Matches(item.path)) continue;
                if (item.group != group)
                {
                    group = item.group;
                    EditorGUILayout.Space(6);
                    EditorGUILayout.LabelField(group, EditorStyles.boldLabel);
                }
                var target = targets[i];
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(new GUIContent(item.label, item.path), GUILayout.Width(174));
                    using (new EditorGUI.DisabledScope(!target))
                    {
                        if (GUILayout.Button(new GUIContent(target ? target.name : "路径缺失", item.path),
                            EditorStyles.miniButton, GUILayout.ExpandWidth(true)))
                        {
                            EditorUtility.FocusProjectWindow();
                            Selection.activeObject = target;
                            EditorGUIUtility.PingObject(target);
                        }
                    }
                    if (GUILayout.Button("复制路径", EditorStyles.miniButton, GUILayout.Width(65)))
                        EditorGUIUtility.systemCopyBuffer = item.path;
                }
            }
            if (group == null) EditorGUILayout.HelpBox("没有匹配项，请试试“运动”“动作”或“城市”。", MessageType.Info);
            EditorGUILayout.EndScrollView();
        }

        private bool Matches(string value) => value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
