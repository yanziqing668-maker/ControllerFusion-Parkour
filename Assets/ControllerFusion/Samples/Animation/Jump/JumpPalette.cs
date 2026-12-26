using UnityEngine;
using J = ControllerFusion.JumpMatrix;
namespace ControllerFusion.Samples
{
    public sealed class JumpPalette : ScriptableObject
    {
        [System.Serializable]
        public sealed class Row
        {
            public bool enabled=true;
            public float min=0, max=20, seconds=.72f;
            public bool Valid => float.IsFinite(min) && float.IsFinite(max) && float.IsFinite(seconds)
                && min>=0 && max>min && seconds>0;
        }
        public bool active=true;
        [Range(.3f,.78f)] public float levelWindow=.78f;
        public Row front=new Row(),layout=new Row(),side=new Row(),twist=new Row();
        internal int Version {get;private set;}
        void OnValidate()=>Version++;
        internal J.Selector Compile()
        {
            var list=new System.Collections.Generic.List<J.Candidate>();
            void Add(Row row,string key)
            {
                if(row==null || !row.Valid || !row.enabled)return;
                for(int i=1;i<=5;i++)
                    list.Add(new J.Candidate {Rule=list.Count+1,Key=key,Source=J.Source.Ground,
                        Input=(J.Direction)i,Min=row.min,Max=row.max,Seconds=row.seconds,Bound=true});
            }
            Add(front,J.Keys.Front);Add(layout,J.Keys.Layout);Add(side,J.Keys.Side);Add(twist,J.Keys.Twist);
            return new J.Selector(list.ToArray());
        }
        public string Preview(float speed,float seconds,bool lateral)
        {
            if(!active)return "使用原有选择";
            seconds=Mathf.Min(seconds,levelWindow,.78f);
            var entry=new J.Entry{Source=J.Source.Ground,Input=J.Direction.Forward,Vx=0,Vz=speed,
                AvailableSeconds=seconds,ManualFront=!lateral,ManualSide=lateral};
            var s=Compile();
            string Next(long id)
            {
                var result=s.Enter(id,entry);
                return result.Reason==J.Reason.Selected ? result.Key.ToString() : "普通跳 · "+result.Reason;
            }
            return Next(1)+" → "+Next(2);
        }
    }

    internal sealed class JumpSelection
    {
        readonly JumpPalette palette;
        internal JumpSelection(MotionSet set)
        {
            palette=MotionSet.Resolve(set ? set.jump : null,"JumpPalette");
        }
        J.Selector selector;
        int revision;
        long serial;
        internal BlendPose Pick(BlendPose approved,bool front,bool side,Vector3 approach,
            System.Numerics.Vector2 input,float clearance)
        {
            if(!palette || !palette.active || approved==BlendPose.None)return approved;
            if(selector==null || revision!=palette.Version)
            {
                selector=palette.Compile();
                revision=palette.Version;
            }
            var e=new J.Entry {Source=J.Source.Ground,Input=J.Entry.Relative(input.X,input.Y,.1f),
                Vx=approach.x,Vz=approach.z,AvailableSeconds=Mathf.Min(.78f,palette.levelWindow),
                ManualFront=front,ManualSide=side,Approved=approved==BlendPose.FrontAir||approved==BlendPose.Layout ? J.Style.Front : J.Style.Side};
            // Filter before selection so an unavailable clip cannot consume repeat history.
            int excluded = 0;
            if (!front && !side)
            {
                if (!(clearance >= 2.8f)) return BlendPose.None;
                if (clearance < 3.6f) excluded |= 1 << (int)J.Pose.Layout;
                if (clearance < 2.95f) excluded |= 1 << (int)J.Pose.SideTwist;
            }
            var result=selector.Enter(++serial,e,excluded);
            return result.Key switch
            {
                J.Pose.FrontAir => BlendPose.FrontAir,
                J.Pose.Layout => BlendPose.Layout,
                J.Pose.SideAir => BlendPose.SideAir,
                J.Pose.SideTwist => BlendPose.SideTwist,
                _ => BlendPose.None
            };
        }
    }
}
