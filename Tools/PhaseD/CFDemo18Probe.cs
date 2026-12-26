#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using System.IO;
namespace ControllerFusion.Samples
{
    [DefaultExecutionOrder(210)]
    public class CFDemo18Probe : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartProbe()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "ControllerFusion_Parkour" && File.Exists("Library/Demo18.run")) new GameObject("probe").AddComponent<CFDemo18Probe>();
        }
        bool background;
        int capture;
        InputSettings orig;
        Mouse mouse;
        Keyboard kb;
        int frame, hz, jump, mode;
        FusionLabOverlay overlay;
        ControllerFusionPlayer p;
        StreamWriter w;
        Unity.Profiling.ProfilerRecorder gc, main, calls, triangles;
        struct Row { public int frame,stage; public string state; public long gc,main,calls,triangles; public float rush, fov,wall; }
        readonly Row[] rows=new Row[15000];
        double stamp;
        void Start()
        {

            var cfg=File.ReadAllLines("Library/Demo18.run");
            dir="Library/Demo18/"+cfg[0];
            Directory.CreateDirectory(dir);
            hz=int.Parse(cfg[1]);
            modes=cfg[2].Split(',');
            p=FindObjectOfType<ControllerFusionPlayer>();
            overlay = FindObjectOfType<FusionLabOverlay>();
            mouse = Mouse.current;
            if (mouse != null && mouse.enabled) InputSystem.DisableDevice(mouse);
            else mouse = null;
            orig = InputSystem.settings;
            var cfgInput = Instantiate(orig);
            cfgInput.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            cfgInput.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings = cfgInput;
            background = Application.runInBackground;
            capture = Time.captureFramerate;
            Application.runInBackground = true;
            Time.captureFramerate = hz;
            kb = InputSystem.AddDevice<Keyboard>();

            gc=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory,"GC Allocated In Frame");
            main=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal,"Main Thread");
            triangles=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render,"Triangles Count");
            calls=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render,"Draw Calls Count");
            Begin();
        }
        string dir,last;
        string[] modes;
        int index, grips, wait, cooldown;
        void Begin(){
            mode=int.Parse(modes[index]);
            if (mode >= 80 && mode <= 83) mode=8; // Same input, separate retry files.
            frame=grips=wait=cooldown=0; last="";
            w=new StreamWriter($"{dir}/{modes[index]}.csv"){AutoFlush=true};
            w.AutoFlush=false;
            w.WriteLine("frame,stage,state,gcBytes,mainNs,drawCalls,rush,fov,elapsedMs,triangles");
            stamp=Time.realtimeSinceStartupAsDouble;
        }
        Animator rig;
        float Knee(HumanBodyBones thigh, HumanBodyBones shin, HumanBodyBones foot) {
            var k=rig.GetBoneTransform(shin).position;
            return Vector3.Angle(k-rig.GetBoneTransform(thigh).position,rig.GetBoneTransform(foot).position-k);
        }
        SkylineEffects fx;
        readonly float[] samples = new float[256];
        float peak;
        void LateUpdate(){
            if(!rig) rig=p.GetComponentInChildren<Animator>();
            if(!kb.added)return;
            frame++;
            var state=new KeyboardState();
            var m=p.Motion; var pos=m.Position; var v=m.Velocity;
            var n=p.CurrentStateName;
            var hud=overlay.CircuitStatus??"";
            bool active=frame>hz/3;
            if(frame==hz/6)state.Press(mode==0?Key.I:mode<=2||mode==8?Key.F12:mode==3?Key.Digit7:Key.Digit8);
            if(active && n=="BarSwingState" && last!=n)
            {
                grips++;
                if(grips==2 && mode==2)wait=hz;
                if(mode==8 && p.PoleHeading.HasValue)wait=hz*2;
            }
            last=n;
            bool drive=active && wait--<=0;
            bool space=false,slide=false;
            int stage=-5; float metres=0;
            if(drive){
                state.Press(Key.LeftShift);state.Press(Key.W);
                var course=overlay.ActiveCourse;
                if(course!=null)GuideProbe(course,pos,n,out stage,out metres,out space,out slide);
                if(stage==0 && metres < -21 && mode>=5 && mode<=7){
                    if(mode==5)state=new KeyboardState(Key.W);
                    if(mode==6 && n=="PlayerRollingState"){state=new KeyboardState(); drive=false;}
                    if(mode==7 && n=="PlayerFallingState" && v.y<-4){state=new KeyboardState(); drive=false;}
                }
                if(space && cooldown<=0){state.Press(Key.Space);cooldown=hz/3;}else space=false;
                if(slide)state.Press(Key.C);
            }
            cooldown--;
            if(!fx && active)fx=FindObjectOfType<SkylineEffects>();
            var camera=Camera.main;
            double now=Time.realtimeSinceStartupAsDouble;
            rows[frame]=new Row{frame=frame,stage=stage,state=n,gc=gc.Valid?gc.LastValue:-1,main=main.Valid?main.LastValue:-1,triangles=triangles.Valid?triangles.LastValue:-1,calls=calls.Valid?calls.LastValue:-1,rush=fx?fx.Intensity:0,fov=camera.fieldOfView,wall=(float)((now-stamp)*1000)};
            stamp=now;
            if(dir.EndsWith("/visual") && (frame==50||frame==145||frame==1290||frame==3960))ScreenCapture.CaptureScreenshot($"{dir}/{frame}.png");
            kb.MakeCurrent();InputSystem.QueueStateEvent(kb,state);
            if(active && (hud.StartsWith("FINISH")||hud.StartsWith("MISSED")||frame>hz*100 || (mode>=5 && mode<=7 && stage==0 && metres < -15 && frame>hz*37))){
                for(int j=1;j<=frame;j++){
                    var r=rows[j];
                    w.WriteLine(System.FormattableString.Invariant($"{j},{r.stage},{r.state},{r.gc},{r.main},{r.calls},{r.rush},{r.fov},{r.wall},{r.triangles}"));
                }
                w.Dispose();
                File.WriteAllText($"{dir}/{modes[index]}.txt",hud);
                if(++index<modes.Length)Begin();
                else{
                    File.WriteAllText(dir+"/done","complete");
                    File.Delete("Library/Demo18.run");
                    enabled=false;
                    UnityEditor.EditorApplication.isPlaying=false;
                }
            }
        }
        void OnDestroy()
        {

            gc.Dispose(); main.Dispose(); calls.Dispose(); triangles.Dispose(); w?.Dispose();
            if (kb != null && kb.added) InputSystem.RemoveDevice(kb);
            if (mouse != null && mouse.added) InputSystem.EnableDevice(mouse);
            if (orig) InputSystem.settings = orig;
            Time.captureFramerate = capture;
            Application.runInBackground = background;
        }

        static void GuideProbe(PreviewCourse course,Vector3 world,string n,out int stage,out float metres,out bool jump,out bool slide){
            stage=-5;metres=0;jump=slide=false;
            if(!course.TryGetProgress(world,out var progress))return;
            stage=progress.Stage;
            metres=progress.Metres;
            bool Near(float x,float t)=>x>=t && x<t+1;
            if(stage==CircuitProgress.Approach){
                slide=metres>=82 && metres<89;
                jump=Near(metres,14.3f)||Near(metres,100)||Near(metres,117)||Near(metres,128)||Near(metres,155.4f);
                return;
            }
            if(progress.AtGoal)return;
            if(stage>=0 && metres<0){
                float d=-metres;
                slide=stage==2 && d<50 && d>42;
                jump=(stage==0||stage==2||stage==3)&&Near(-d,-4.6f)
                    ||stage==0&&Near(-d,-16.9f)||stage==2&&(Near(-d,-32)||Near(-d,-16))
                    ||stage==3&&(Near(-d,-41)||Near(-d,-23));
                return;
            }
            float length=progress.ArcLength;
            if(n=="PlayerWallRunningState")
                jump=stage==3?Near(metres,16)||Near(metres,36)||Near(metres,56)||Near(metres,74):metres>=length-3;
        }
    }
}
#endif
