#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
namespace ControllerFusion.Samples
{
    public static class MotionMigration
    {
        const string file="Assets/ControllerFusion/Resources/MotionSet.asset";
        static Keyframe Key(float t,float frame,float slope)=>new Keyframe(t,frame/30, slope/30,slope/30);
        static void Timing(MotionSlot s)
        {
            if(s.id=="Pose/Rise" && s.clip==s.baseline && s.endTime==0)s.endTime=.8f;
            if(!s.Air || s.airTiming!=null && s.airTiming.length>0)return;
            s.airTiming=s.id switch
            {
                "Pose/FrontAir"=>new AnimationCurve(Key(0,0,30),Key(.40f,10,22),Key(.78f,20,19),Key(.98f,22,0)),
                "Pose/SideAir"=>new AnimationCurve(Key(0,0,27),Key(.26f,7,19),Key(.37f,9,20),Key(.55f,16,27),Key(.815f,20.5f,15),Key(.98f,22,0)),
                "Pose/Layout"=>new AnimationCurve(Key(0,0,30),Key(.37f,14,35),Key(.72f,23,18),Key(.94f,26,0)),
                _=>new AnimationCurve(Key(0,0,27),Key(.38f,11,25),Key(.72f,20,19),Key(.94f,23,0))
            };
        }
        private static readonly string[] Gaits = { "Walk", "WalkStop", "Jog", "JogStop", "Boost", "Stop_Front" };

        public static IEnumerable<string> RequiredSlots()
        {
            foreach (BlendPose pose in System.Enum.GetValues(typeof(BlendPose)))
                if (pose != BlendPose.None) yield return "Pose/" + pose;
            foreach (var gait in Gaits) yield return "Root/" + gait;
            yield return "Movement/Boost";
        }

        [MenuItem("Controller Fusion/Check Motion Set")]
        static void Check()
        {
            var set=MotionSet.Load();
            var errors=new List<string>();
            var ids=new HashSet<string>();
            foreach(var slot in set.slots)
            {
                if(!slot || !slot.Valid || !ids.Add(slot.id)){errors.Add("Missing, duplicate or invalid slot: "+slot);continue;}
                if(slot.Air && slot.Clock()==null)errors.Add("Invalid timing "+slot.id);
                if(slot.id.StartsWith("Animator/") && !slot.original)errors.Add("Missing source "+slot.id);
            }
            foreach(BlendPose pose in System.Enum.GetValues(typeof(BlendPose)))
                if(pose!=BlendPose.None && !ids.Contains("Pose/"+pose))errors.Add("Missing "+pose);
            if(!set.jump || !set.landing || !set.flow || !set.slide || !set.flow.Valid())errors.Add("Missing or invalid profile");
            if(set.landing)for(int i=0;i<5;i++)if(!set.landing.Cell(i)||!set.landing.Cell(i).Valid)errors.Add("Landing "+i);
            var summary=$"{ids.Count} slots, {errors.Count} errors";
            System.IO.File.WriteAllLines("Library/MotionCheck.txt",new[]{summary}.Concat(errors));
            if(errors.Count>0)Debug.LogError(string.Join("\n",errors));else Debug.Log(summary);
        }
        [MenuItem("Controller Fusion/Migrate Motion Set")]
        static void Migrate()
        {
            if(AssetDatabase.LoadMainAssetAtPath(file)) return;
            var set=ScriptableObject.CreateInstance<MotionSet>();
            set.jump=Resources.Load<JumpPalette>("JumpPalette");
            set.landing=Resources.Load<LandingPalette>("LandingPalette");
            set.slide=Resources.Load<SlideLens>("SlideLens");
            set.flow=AssetDatabase.LoadAssetAtPath<FlowProfile>(FlowProfile.Path);
            var source=new SerializedObject(Resources.Load<ParkourLibrary>("ParkourBaked"));
            var items=source.FindProperty("entries");
            var rows=new List<MotionSlot>();
            MotionSlot Add(string id,AnimationClip clip,AnimationClip original=null)
            {
                if(!clip)throw new System.Exception("Missing "+id);
                var s=ScriptableObject.CreateInstance<MotionSlot>();
                s.name=id.Replace('/','_');
                s.id=id;s.original=original;s.clip=s.baseline=clip;
                rows.Add(s);
                return s;
            }
            AnimationClip Read(string key,AnimationClip match=null)
            {
                for(int i=0;i<items.arraySize;i++)
                {
                    var e=items.GetArrayElementAtIndex(i);
                    if(e.FindPropertyRelative("key").stringValue.EndsWith(key,System.StringComparison.Ordinal)
                        && (!match || e.FindPropertyRelative("source").objectReferenceValue==match))
                        return e.FindPropertyRelative("asset").objectReferenceValue as AnimationClip;
                }
                return null;
            }
            foreach(var t in set.flow.transitions)
            {
                var s=Add("Pose/"+t.action,Read(t.stripTurn?"turn":"pose",t.clip));
                s.fadeIn=t.fadeIn;s.fadeOut=t.fadeOut;s.interrupt=t.interrupt;s.releaseAt=t.releaseAt;
                s.weight=t.weight;s.rate=t.rate;s.offset=t.offset;s.ease=t.ease;
            }
            void Air(string name,AnimationClip clip)
            {
                var s=Add("Pose/"+name,clip);
                s.fadeIn=.15f;s.fadeOut=.17f;
            }
            Air("FrontAir",Read("pose",Read("@Jmp_FrontAir_A.FBX")));
            Air("SideAir",Read("pose",Read("@Jmp_SideAir_A.FBX")));
            Air("Layout",Resources.Load<AnimationClip>("AirClips/FlowFrontAir_B"));
            Air("SideTwist",Resources.Load<AnimationClip>("AirClips/FlowSideAir_C"));
            foreach(string side in new[]{"Left","Right"})
            {
                var s=Add("Pose/Exit"+side,Resources.Load<AnimationClip>("AirClips/FlowWallExit"+side));
                s.fadeIn=.09f;s.fadeOut=.15f;s.interrupt=.09f;s.weight=.88f;s.releaseAt=Mathf.Min(.29f,s.clip.length*.72f);
            }
            var controller=AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/ControllerFusion/Animations/Fusion_Locomotion.controller");
            var hang=Add("Pose/HangSwing",controller.animationClips.First(c=>c.name=="Hanging Idle"));
            hang.fadeOut=.12f;hang.interrupt=.13f;
            foreach(var clip in controller.animationClips.Distinct())
            {
                if(!clip || !clip.humanMotion)continue;
                var replacement=clip.name switch {
                    "Wall Run"=>Read("@HiWall_LDash_Loop.FBX"),
                    "Wall Jump"=>Read("@Wall_Jump_Cross_All_L.FBX"),
                    _=>Read(clip.name)
                };
                var s=Add("Animator/"+clip.name,replacement ? replacement : clip,clip);
                if(clip.name=="A_Dash") s.eventDelay=.08f;
            }
            Add("Movement/Boost",Read("@Mvm_Boost.FBX"));
            foreach(var gait in Gaits)
            {
                var root=Read("@Mvm_"+(gait=="Stop_Front"?"BoostEnd":gait)+"_Root.FBX");
                Add("Root/"+gait,Read("extract",root));
            }
            foreach(var s in rows)Timing(s);
            var report=rows.Select(s=>s.id+" "+s.clip.name+" "+s.Valid).ToArray();
            System.IO.File.WriteAllLines("Library/MotionSet.txt",report);
            if(rows.Any(s=>!s.Valid)||rows.Select(s=>s.id).Distinct().Count()!=rows.Count)
                throw new System.Exception("Check Library/MotionSet.txt for invalid clips or duplicate keys");
            set.slots=rows.ToArray();
            AssetDatabase.CreateAsset(set,file);
            foreach(var s in rows)AssetDatabase.AddObjectToAsset(s,set);
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssetIfDirty(set);
            AssetDatabase.ImportAsset(file);
            Selection.activeObject=set;
        }
    }
}
#endif
