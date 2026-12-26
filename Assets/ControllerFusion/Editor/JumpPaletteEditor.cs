using UnityEditor;
using UnityEngine;
using ControllerFusion.Samples;

[CustomEditor(typeof(JumpPalette))]
public sealed class JumpPaletteEditor : Editor
{
    const string Path="Assets/ControllerFusion/Resources/JumpPalette.asset";
    float speed=9, seconds=.78f;
    string result;
    [MenuItem("Controller Fusion/动作设计/跳跃矩阵")]
    static void Open()
    {
        var data=AssetDatabase.LoadAssetAtPath<JumpPalette>(Path);
        if (!data)
        {
            data=CreateInstance<JumpPalette>();
            AssetDatabase.CreateAsset(data,Path);
        }
        Selection.activeObject=data;
        EditorGUIUtility.PingObject(data);
    }
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        EditorGUILayout.PropertyField(serializedObject.FindProperty("active"),new GUIContent("启用地面起跳矩阵"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("levelWindow"),new GUIContent("平地时间预算 (秒)"));
        EditorGUILayout.HelpBox("疾跑自动选择先检查地形。X 优先前翻，Z 优先侧翻。速度含下限、不含上限。时间不足或只剩上次动作时回到普通跳。",MessageType.Info);
        Row("front","前翻 · FrontAir");
        Row("layout","展体 · Layout");
        Row("side","侧翻 · SideAir");
        Row("twist","侧旋 · SideTwist");
        if(serializedObject.ApplyModifiedProperties()) result=null;
        EditorGUILayout.LabelField("连续两跳预览 · 手动选择",EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        speed=EditorGUILayout.Slider("水平速度 (m/s)",speed,0,32);
        seconds=EditorGUILayout.Slider("可用时间 (秒)",seconds,0,.78f);
        if(EditorGUI.EndChangeCheck())result=null;
        if(GUILayout.Button("计算前翻与侧翻候选"))
        {
            var p=(JumpPalette)target;
            result="X   "+p.Preview(speed,seconds,false)+"\nZ   "+p.Preview(speed,seconds,true);
        }
        if(result!=null)EditorGUILayout.HelpBox(result,MessageType.Info);
    }
    void Row(string key,string title)
    {
        var row=serializedObject.FindProperty(key);
        using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            var enabled=row.FindPropertyRelative("enabled");
            EditorGUILayout.PropertyField(enabled,new GUIContent(title));
            if(!enabled.boolValue)return;
            var min=row.FindPropertyRelative("min");
            var max=row.FindPropertyRelative("max");
            var time=row.FindPropertyRelative("seconds");
            EditorGUILayout.PropertyField(min,new GUIContent("最低速度 (m/s)"));
            EditorGUILayout.PropertyField(max,new GUIContent("速度上限 (m/s)"));
            EditorGUILayout.PropertyField(time,new GUIContent("最短时间 (秒)"));
            if(!(min.floatValue>=0 && max.floatValue>min.floatValue && time.floatValue>0 &&
                time.floatValue<=serializedObject.FindProperty("levelWindow").floatValue && float.IsFinite(max.floatValue)))
                EditorGUILayout.HelpBox("区间无效或超出预算，此动作不会入选。",MessageType.Warning);
        }
    }
}
