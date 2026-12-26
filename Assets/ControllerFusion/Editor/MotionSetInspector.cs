using UnityEngine;
using UnityEditor;
using ControllerFusion.Samples;
using System.Collections.Generic;
using System.Linq;

[CustomEditor(typeof(MotionSlot))]
public sealed class MotionSlotInspector : Editor
{
    Editor preview;
    MotionArt art;
    void OnEnable()
    {
        if (((MotionSlot)target).id == "Animator/Wall Run") art = Resources.Load<MotionArt>(MotionArt.Key);
    }
    void OnDisable(){if(preview)DestroyImmediate(preview);}
    void Field(string key,string label)=>EditorGUILayout.PropertyField(serializedObject.FindProperty(key),new GUIContent(label));
    public override void OnInspectorGUI()
    {
        var row=(MotionSlot)target;
        serializedObject.Update();
        EditorGUILayout.LabelField(row.id+"    /    重新进入 Play 加载片段",EditorStyles.miniLabel);
        Field("clip","播放片段");
        if (art && art.CanUseLoop(row))
        {
            EditorGUILayout.HelpBox("正式场景使用动作表现中的 " + art.wallLoop.name +
                "。手工更换本槽片段后以本槽为准。", MessageType.Info);
            if (GUILayout.Button("定位墙跑循环片")) Selection.activeObject = art;
        }
        if(row.original) Field("eventDelay","原事件后移（秒）");
        if(row.Pose)
        {
            if(row.id!="Pose/HangSwing" && row.id!="Pose/Rise" && row.id!="Pose/Slide")
            {
                float span=Mathf.Max(.01f,row.releaseAt+row.fadeOut);
                var rect=EditorGUILayout.GetControlRect(false,22);
                float start=rect.width*Mathf.Clamp01(row.releaseAt/span);
                EditorGUI.DrawRect(rect,new Color(.55f,.27f,.06f));
                EditorGUI.DrawRect(new Rect(rect.x,rect.y,start,rect.height),new Color(.05f,.34f,.32f));
                EditorGUI.DrawRect(new Rect(rect.x,rect.y,Mathf.Min(start,rect.width*row.fadeIn/span),rect.height),new Color(.15f,.34f,.55f));
                var text=new GUIStyle(EditorStyles.boldLabel){alignment=TextAnchor.MiddleCenter};
                text.normal.textColor=Color.white;
                GUI.Label(rect,$"淡入 {row.fadeIn:F2}    收势 {row.releaseAt:F2}    结束 {span:F2} s",text);
            }
            Field("fadeIn","淡入秒");Field("fadeOut","淡出秒");Field("interrupt","中断淡出秒");
            bool sync=row.id=="Pose/Rise" || row.id=="Pose/Slide";
            if(!sync && row.id!="Pose/HangSwing")Field("releaseAt","收势起点（秒）");
            Field("offset","片段起点（秒）");
            if(row.id=="Pose/Rise")Field("endTime","结束秒（0 用全长）");
            if(row.Air)
            {
                Field("airTiming","腾空秒 → 片段秒");
                EditorGUILayout.HelpBox("从 0 秒开始，片段时间单调递增。使用平滑的出切线控制播放速度。",MessageType.None);
            }
            Field("weight","峰值权重");
            if(!sync)Field("rate","播放倍率");
            Field("ease","混合权重曲线");
            if(sync)EditorGUILayout.HelpBox("进度跟随 Motor，离开动作时收势。",MessageType.Info);
        }
        serializedObject.ApplyModifiedProperties();
        if(!row.Valid)EditorGUILayout.HelpBox("请检查 Humanoid 类型、时间范围、权重和曲线。无效槽将使用旧配置。",MessageType.Error);
        if(row.clip)
        {
            EditorGUILayout.LabelField($"{row.clip.length:F3} 秒   {row.clip.frameRate:F0} fps   {(row.clip.isLooping?"循环":"单次")}");
            if(row.baseline && row.baseline.isLooping!=row.clip.isLooping)
                EditorGUILayout.HelpBox("与默认片段的循环设置不同，请检查接缝。",MessageType.Warning);
            if(row.clip!=row.baseline && row.id.StartsWith("Root/"))
                EditorGUILayout.HelpBox("此处需要已提取根位移的制动采样片段。",MessageType.Warning);
        }
        using(new EditorGUILayout.HorizontalScope())
        {
            if(GUILayout.Button("定位片段"))EditorGUIUtility.PingObject(row.clip);
            if(GUILayout.Button("恢复初始片段")){Undo.RecordObject(row,"Restore clip");row.clip=row.baseline;EditorUtility.SetDirty(row);}
        }
        if(row.clip)
        {
            CreateCachedEditor(row.clip,null,ref preview);
            if(preview && preview.HasPreviewGUI())
            {
                using(new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))preview.OnPreviewSettings();
                preview.OnInteractivePreviewGUI(GUILayoutUtility.GetRect(80,245,GUILayout.ExpandWidth(true)),EditorStyles.helpBox);
            }
        }
    }
}

[CustomEditor(typeof(MotionSet))]
public sealed class MotionSetInspector : Editor
{
    static readonly string[] tabs={"片库","起跳","落地","交接","镜头","动力","连招","表现"};
    static readonly string[] groups={"全部","姿势","基础","疾跑","采样","异常"};
    static readonly string[] prefixes={"","Pose/","Animator/","Movement/","Root/"};
    static readonly string[] cells={"轻 · 静止","轻 · 移动","深 · 静止","深 · 移动","高速"};
    static readonly Dictionary<string,string> labels=new Dictionary<string,string>{
        {"WalkStart","起步"},{"JogStart","起跑"},{"Land","落地"},{"Idle","待机"},{"LandingIdle","落地回正"},{"SprintLand","疾跑落地"},
        {"Slide","滑铲"},{"Rise","翻台"},{"FrontAir","前翻"},{"Layout","展体"},{"SideAir","侧翻"},{"SideTwist","侧旋"},
        {"ExitLeft","左墙脱出"},{"ExitRight","右墙脱出"},{"HangSwing","抓杆悬挂"},{"PivotLeft","左折返"},{"PivotRight","右折返"},
        {"ArcLeft","左转"},{"ArcRight","右转"},{"A_Dash","冲刺"},{"A_Jump","跳跃"},{"A_Falling Idle","坠落"},{"A_HardStop","急停"},
        {"Wall Run","贴墙跑"},{"Wall Jump","蹬墙跳"},{"Vault","翻越"},{"A_Sprinting Forward Roll","翻滚"},{"Boost","疾跑"}
    };
    static string Label(MotionSlot row)
    {
        var key=row.id.Substring(row.id.IndexOf('/')+1);
        return labels.TryGetValue(key,out var title)?title+" · "+key:key;
    }
    int tab=6,group;
    string filter="";
    Vector2 scroll;
    MotionSlot current;
    Editor child,detail;
    MotionSet Set=>(MotionSet)target;
    MotionArt art;
    void OnEnable() => art = Resources.Load<MotionArt>(MotionArt.Key);
    [MenuItem("Controller Fusion/动作设计/动作表现")]
    public static void OpenArt()
    {
        Selection.activeObject = Resources.Load<MotionArt>(MotionArt.Key);
    }
    [MenuItem("Controller Fusion/动作设计/动作总库")]
    public static void Open()
    {
        var set=Resources.Load<MotionSet>("MotionSet");
        Selection.activeObject=set;
        EditorGUIUtility.PingObject(set);
    }
    void OnDisable(){if(child)DestroyImmediate(child);if(detail)DestroyImmediate(detail);}
    void Show(Object obj,ref Editor editor)
    {
        if(!obj){EditorGUILayout.HelpBox("缺少绑定，请在上方指定资产。",MessageType.Warning);return;}
        CreateCachedEditor(obj,null,ref editor);
        editor.OnInspectorGUI();
    }
    int route;
    float bias=.8f,speed=14,cross=1.2f;
    bool positive,shortLink;
    int manual;
    static readonly string[] routes={"横杆脱出","竖杆脱出","蹬墙横跳"};
    static readonly Color teal=new Color(.055f,.37f,.35f), amber=new Color(.58f,.29f,.065f);
    static void Strip(string text, Color bg)
    {
        Rect r=EditorGUILayout.GetControlRect(false,25);
        EditorGUI.DrawRect(r,bg);
        var label=new GUIStyle(EditorStyles.boldLabel){alignment=TextAnchor.MiddleLeft,clipping=TextClipping.Clip};
        label.normal.textColor=Color.white;
        GUI.Label(r,new GUIContent("   "+text,text),label);
    }
    static void Band(float fraction,string a,string b)
    {
        var r=EditorGUILayout.GetControlRect(false,24);
        float width=r.width*Mathf.Clamp01(fraction);
        EditorGUI.DrawRect(r,amber);
        EditorGUI.DrawRect(new Rect(r.x,r.y,width,r.height),teal);
        var style=new GUIStyle(EditorStyles.boldLabel){alignment=TextAnchor.MiddleLeft};
        style.normal.textColor=Color.white;
        GUI.Label(r,"  "+a,style);
        style.alignment=TextAnchor.MiddleRight;
        GUI.Label(r,b+"  ",style);
        EditorGUI.DrawRect(new Rect(r.x+width-1,r.y,2,r.height),Color.white);
    }
    void Mapping(string label,string key,bool hit)
    {
        var prop=serializedObject.FindProperty(key);
        var slot=Set.AirSlot((MotionSet.AirMove)prop.enumValueIndex);
        using(new EditorGUILayout.HorizontalScope())
        {
            var mark=GUILayoutUtility.GetRect(4,20,GUILayout.Width(4));
            EditorGUI.DrawRect(mark,hit?teal:Color.gray);
            GUILayout.Label(label,GUILayout.Width(78));
            EditorGUILayout.PropertyField(prop,GUIContent.none,GUILayout.Width(66));
            if(GUILayout.Button(slot && slot.clip ? slot.clip.name : "未绑定",EditorStyles.objectField,GUILayout.MinWidth(54)) && slot)
                EditorGUIUtility.PingObject(slot.clip);
        }
    }
    void Routes()
    {
        var set=Set;
        route=GUILayout.Toolbar(route,routes);
        using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField("条件预览    /    不驱动角色",EditorStyles.boldLabel);
            if(route==0)
            {
                var p=serializedObject.FindProperty("sideThreshold");
                EditorGUILayout.Slider(p,.2f,.95f,"侧向分界");
                Band(p.floatValue,"直出 ≤ "+p.floatValue.ToString("0.00"),"侧向");
                bias=EditorGUILayout.Slider("累计侧向量 |A / D|",bias,0,1);
                shortLink=EditorGUILayout.Toggle("短距离接力",shortLink);
            }
            if(route==1)
            {
                positive=EditorGUILayout.Toggle("右手在上",positive);
                manual=GUILayout.Toolbar(manual,new[]{"按握姿","X 强制前翻","Z 强制侧翻"});
            }
            if(route==2)
            {
                var p=serializedObject.FindProperty("kickSpeed");
                EditorGUILayout.Slider(p,8,18,"花式起速 (m/s)");
                Band(p.floatValue/22,"基础","花式 > "+p.floatValue.ToString("0.0"));
                speed=EditorGUILayout.Slider("水平速度 (m/s)",speed,0,22);
                cross=EditorGUILayout.Slider("跨墙时间 (秒)",cross,0,2);
                positive=EditorGUILayout.Toggle("右侧动作",positive);
                EditorGUILayout.HelpBox("速度须超过分界。跨墙时间小于 1 秒时保留基础蹬墙，0 表示未指定。",MessageType.None);
            }
        }
        serializedObject.ApplyModifiedProperties();
        bool bypass=route==0?shortLink:route==1?manual!=0:speed<=set.kickSpeed || cross>0 && cross<1;
        bool second=route==0?bias>set.sideThreshold:positive;
        using(new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Space(8);
            GUILayout.Label("触发条件",EditorStyles.miniBoldLabel,GUILayout.Width(78));
            GUILayout.Label("动作",EditorStyles.miniBoldLabel,GUILayout.Width(66));
            GUILayout.Label("当前片段",EditorStyles.miniBoldLabel);
        }
        if(route==0){Mapping("直出 ≤ 分界","barStraight",!bypass&&!second);Mapping("侧向 > 分界","barSide",!bypass&&second);}
        if(route==1){Mapping("左手在上","poleNegative",!bypass&&!second);Mapping("右手在上","polePositive",!bypass&&second);}
        if(route==2){Mapping("左侧动作","kickLeft",!bypass&&!second);Mapping("右侧动作","kickRight",!bypass&&second);}
        serializedObject.ApplyModifiedProperties();
        if(bypass && route!=1)
        {
            Strip(route==0?"短接力  →  伸手接下一处":"保留基础蹬墙动作",amber);
            return;
        }
        var move=route==0?set.Bar(bias):route==2?set.Kick(positive?1:-1):
            manual==1?MotionSet.AirMove.前翻:manual==2?MotionSet.AirMove.侧翻:set.Pole(positive?1:-1);
        var slot=set.AirSlot(move);
        if(!slot || !slot.Valid){EditorGUILayout.HelpBox("槽位或片段无效，请到片库修复。",MessageType.Error);return;}
        Strip("命中   "+move+"   /   "+slot.clip.name,teal);
        EditorGUILayout.HelpBox("下方修改作用于所有使用「"+move+"」的路线。只改本行时请使用上方动作下拉框。",MessageType.None);
        Show(slot,ref child);
    }
    void Handoff()
    {
        Strip("01    接杆   /   身体跟随，双手贴杆",teal);
        Field("barIn");Field("poleIn");
        EditorGUILayout.PropertyField(serializedObject.FindProperty("catchDegrees"),new GUIContent("骨盆转速上限 (°/s)"));
        Field("catchEase");
        Strip("02    脱出   /   收势与入墙",teal);
        Field("barOut");Field("poleOut");Field("releaseEase");
        EditorGUILayout.PropertyField(serializedObject.FindProperty("wallBlend"),new GUIContent("入墙承接秒"));
        Field("wallRelease");Field("wallFade");
        Strip("03    竖杆落地   /   提前收身",teal);
        var time=serializedObject.FindProperty("gatherTime");
        EditorGUILayout.PropertyField(time,new GUIContent("触地前准备秒"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("gatherWeight"),new GUIContent("收身幅度"));
        Field("recover");
        Band(time.floatValue/(time.floatValue+serializedObject.FindProperty("recover").floatValue),"触地前","恢复");
    }

    void Field(string key)=>EditorGUILayout.PropertyField(serializedObject.FindProperty(key),true);
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        var set=Set;
        int errors=set.slots.Count(s=>!s || !s.Valid);
        Strip("动作总库    /    "+set.slots.Length+" 个槽位     "+(errors==0?"片段有效":errors+" 个异常"),errors==0?teal:amber);
        tab=GUILayout.Toolbar(tab,tabs);
        EditorGUILayout.Space();
        switch(tab)
        {
            case 7:
                Strip("动作与步相    /    修改片段后重新进入 Play", teal);
                if (GUILayout.Button("在 Project 中定位动作表现")) OpenArt();
                Field("barReachLead"); Field("transferStride"); Field("wallReachDistance");
                Show(art, ref child);
                Strip("衣摆与马尾    /    总体权重", teal);
                Field("hemWeight"); Field("hemLift"); Field("hemResponse"); Field("hemSwing");
                Field("ponytailWeight"); Field("ponytailSwing");
                break;
            case 6: Routes();break;
            case 0:
                if(GUILayout.Button("检查动作绑定与时间曲线"))EditorApplication.ExecuteMenuItem("Controller Fusion/Check Motion Set");
                group=GUILayout.Toolbar(group,groups);
                filter=EditorGUILayout.TextField(filter,EditorStyles.toolbarSearchField);
                scroll=EditorGUILayout.BeginScrollView(scroll,GUILayout.Height(165));
                MotionSlot first=null;
                bool found=false;
                foreach(var s in set.slots)
                {
                    if(!s){EditorGUILayout.LabelField("丢失动作槽");continue;}
                    if(group==5?s.Valid:!s.id.StartsWith(prefixes[group]))continue;
                    var name=Label(s);
                    if(filter.Length>0 && (s.id+name+(s.clip?s.clip.name:"")).IndexOf(filter,System.StringComparison.OrdinalIgnoreCase)<0)continue;
                    if(!first)first=s;
                    if(GUILayout.Toggle(current==s,(!s.Valid?"! ":s.clip!=s.baseline?"● ":"")+name,EditorStyles.miniButton))current=s;
                    if(current==s)found=true;
                }
                EditorGUILayout.EndScrollView();
                if(!found)current=first;
                if(current)Show(current,ref child);
                else EditorGUILayout.LabelField("无匹配项");
                break;
            case 1:
                Field("jump");Show(set.jump,ref child);
                foreach(string key in new[]{"FrontAir","Layout","SideAir","SideTwist"})
                {
                    var s=set.Find("Pose/"+key);
                    if(!s)continue;
                    using(new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.ObjectField(Label(s),s.clip,typeof(AnimationClip),false);
                        if(GUILayout.Button("编辑",GUILayout.Width(48))){current=s;group=1;filter="";tab=0;}
                    }
                }
                break;
            case 2:
                Field("landing");Show(set.landing,ref child);
                if(set.landing)
                {
                    for(int i=0;i<5;i++)
                    {
                        var cell=set.landing.Cell(i);
                        if(!cell || !cell.Valid)EditorGUILayout.HelpBox(cells[i]+" 绑定无效，将回退基础动作。",MessageType.Warning);
                        if(cell && GUILayout.Button("编辑 "+cells[i]))CreateCachedEditor(cell,null,ref detail);
                    }
                    if(detail && detail.target is LandingAction)detail.OnInspectorGUI();
                }
                break;
            case 3: Handoff();break;
            case 4:
                foreach(string key in new[]{"shotMix","wallPush","barPush","climbPush","descentPitch","travelPush","speedView","launchView","impactView","curveBank","gripView","wallBank","response","slide"})Field(key);
                Show(set.slide,ref child);break;
            case 5:
                Field("flow");
                if(set.flow)
                {
                    var flow=new SerializedObject(set.flow);
                    foreach(string key in new[]{"momentum","handPress","leadFoot"})
                        EditorGUILayout.PropertyField(flow.FindProperty(key),true);
                    flow.ApplyModifiedProperties();
                }
                break;
        }
        serializedObject.ApplyModifiedProperties();
    }
}
