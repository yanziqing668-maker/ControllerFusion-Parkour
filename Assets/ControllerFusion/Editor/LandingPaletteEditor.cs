using UnityEngine;
using UnityEditor;
using ControllerFusion.Samples;

[CustomEditor(typeof(LandingPalette))]
public sealed class LandingPaletteEditor : Editor
{
    const string Path = "Assets/ControllerFusion/Resources/LandingPalette.asset";
    static readonly string[] Fields={"softStill","softMove","firmStill","firmMove","drive"};
    static readonly string[] Labels={"轻 · 原地","轻 · 移动","深 · 原地","深 · 移动","高速 · 移动"};
    float vertical=-9, speed=9;
    bool moving=true;
    [MenuItem("Controller Fusion/动作设计/落地矩阵")]
    public static void Open()
    {
        var palette=AssetDatabase.LoadAssetAtPath<LandingPalette>(Path);
        if(!palette) palette=CreatePalette();
        Selection.activeObject=palette;
        EditorGUIUtility.PingObject(palette);
    }
    public static LandingPalette CreatePalette()
    {
        var existing=AssetDatabase.LoadAssetAtPath<LandingPalette>(Path);
        if(existing) return existing;
        const string folder="Assets/ControllerFusion/Configs/Landing";
        if(!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/ControllerFusion/Configs","Landing");
        var source=new SerializedObject(AssetDatabase.LoadAssetAtPath<FlowProfile>("Assets/ControllerFusion/Configs/FlowProfile.asset"));
        var entries=source.FindProperty("transitions");
        var palette=CreateInstance<LandingPalette>();
        LandingAction Seed(string name,string key,float scale)
        {
            string file=folder+"/"+name+".asset";
            var prior=AssetDatabase.LoadAssetAtPath<LandingAction>(file);
            if(prior)return prior;
            for(int i=0;i<entries.arraySize;i++)
            {
                var item=entries.GetArrayElementAtIndex(i);
                SerializedProperty P(string field)=>item.FindPropertyRelative(field);
                var id=P("action");
                if(id.enumNames[id.enumValueIndex]!=key)continue;
                var a=CreateInstance<LandingAction>();
                a.transition.Clip=(AnimationClip)P("clip").objectReferenceValue;
                a.transition.FadeDuration=P("fadeIn").floatValue;
                a.transition.Speed=P("rate").floatValue;
                a.transition.NormalizedStartTime=P("offset").floatValue/a.transition.Clip.length;
                a.weight=Mathf.Clamp01(P("weight").floatValue*scale);
                a.releaseAt=P("releaseAt").floatValue;
                a.fadeOut=P("fadeOut").floatValue;
                a.interrupt=P("interrupt").floatValue;
                a.ease=P("ease").animationCurveValue;
                AssetDatabase.CreateAsset(a,file);
                return a;
            }
            return null;
        }
        palette.softStill=Seed("SoftStill","LandingIdle",.86f);
        palette.softMove=Seed("SoftMove","Land",1);
        palette.firmStill=Seed("FirmStill","LandingIdle",1);
        palette.firmMove=Seed("FirmMove","Land",1.3f);
        palette.drive=Seed("Drive","SprintLand",1);
        AssetDatabase.CreateAsset(palette,Path);
        return palette;
    }
    static void Band(float value,float max,string left,string right)
    {
        Rect r=EditorGUILayout.GetControlRect(false,22);
        float width=r.width*Mathf.Clamp01(value/max);
        EditorGUI.DrawRect(new Rect(r.x,r.y,width,r.height),new Color(.09f,.42f,.38f));
        EditorGUI.DrawRect(new Rect(r.x+width,r.y,r.width-width,r.height),new Color(.64f,.34f,.08f));
        GUI.Label(r,left+"   "+value.ToString("0.0")+" m/s   "+right,EditorStyles.whiteBoldLabel);
    }
    public override void OnInspectorGUI()
    {
        var matrix=(LandingPalette)target;
        serializedObject.Update();
        EditorGUILayout.LabelField("落地  /  动作选择",EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("active"),new GUIContent("启用表现覆盖"));
        EditorGUILayout.HelpBox("只处理普通落地。翻滚和硬落地由状态机接管。速度取最后有效空中帧，移动意图取同帧输入。空格保留原动作。",MessageType.Info);
        var down=serializedObject.FindProperty("down");
        var fast=serializedObject.FindProperty("fast");
        EditorGUILayout.PropertyField(down,new GUIContent("下落分界 (m/s)"));
        Band(down.floatValue,20,"轻缓冲  <","≤  深缓冲");
        EditorGUILayout.PropertyField(fast,new GUIContent("高速覆盖 (m/s)"));
        Band(fast.floatValue,20,"按落速  <","≤  高速优先");
        if(down.floatValue>15) EditorGUILayout.HelpBox("高于默认下落限速 15 m/s，请检查能否触发。",MessageType.Warning);
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("模拟选择  /  不驱动角色",EditorStyles.boldLabel);
        vertical=EditorGUILayout.Slider("竖直速度 (m/s)",vertical,-25,0);
        speed=EditorGUILayout.Slider("水平速度 (m/s)",speed,0,25);
        moving=EditorGUILayout.Toggle("有移动输入",moving);
        serializedObject.ApplyModifiedProperties();
        int selected=matrix.Pick(vertical,speed,moving);
        EditorGUILayout.BeginHorizontal();
        GUILayout.Label("落速",GUILayout.Width(76));
        GUILayout.Label("无移动输入");GUILayout.Label("有移动输入");
        EditorGUILayout.EndHorizontal();
        void Cell(int i)
        {
            var color=GUI.backgroundColor;
            if(i==selected) GUI.backgroundColor=Color.cyan;
            EditorGUILayout.PropertyField(serializedObject.FindProperty(Fields[i]),GUIContent.none,GUILayout.MinWidth(42));
            GUI.backgroundColor=color;
        }
        for(int i=0;i<2;i++)
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label((i==0?"< ":"≥ ")+matrix.down.ToString("0.0"),GUILayout.Width(76));
            Cell(i*2);Cell(i*2+1);
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.BeginHorizontal();GUILayout.Label("高速移动",GUILayout.Width(76));Cell(4);EditorGUILayout.EndHorizontal();
        serializedObject.ApplyModifiedProperties();
        var hit=matrix.Cell(selected);
        EditorGUILayout.HelpBox(!matrix.active || !hit || !hit.Valid ? "沿用原动作（关闭、空缺或配置无效）" :
            "命中  "+Labels[selected]+"  /  "+hit.transition.Clip.name,MessageType.Info);
        if(hit && GUILayout.Button("编辑选中动作 · Animancer 过渡与权重")) Selection.activeObject=hit;
        if(Application.isPlaying && matrix.LastCell>=0)
            EditorGUILayout.LabelField($"最近实机  {Labels[matrix.LastCell]}   Y {matrix.LastSpeed.x:F1}   XZ {matrix.LastSpeed.y:F1}");
    }
    public override bool RequiresConstantRepaint()=>Application.isPlaying;
}
