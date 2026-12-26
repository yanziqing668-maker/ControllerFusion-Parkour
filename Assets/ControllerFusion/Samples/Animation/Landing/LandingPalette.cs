using UnityEngine;
using ControllerFusion.LandingMatrix;

namespace ControllerFusion.Samples
{
    public sealed class LandingPalette : ScriptableObject
    {
        public bool active=true;
        [Range(1,20)] public float down=8;
        [Range(1,20)] public float fast=11f;
        public LandingAction softStill,softMove,firmStill,firmMove,drive;
        [System.NonSerialized] private Table table;
        private float compiledDown,compiledFast;
        internal void ResetSession()
        {
            LastCell=-1;
            LastSpeed=default;
            PlayCount=0;
        }
        public int PlayCount {get; private set;}
        internal void Played(int cell) { LastCell=cell; PlayCount++; }
        public int LastCell {get; private set;}=-1;
        public Vector2 LastSpeed {get; private set;}
        public LandingAction Cell(int i) => i switch {
            0=>softStill,1=>softMove,2=>firmStill,3=>firmMove,4=>drive,_=>null };
        public int Pick(float vertical,float horizontal,bool moving)
        {
            if (!float.IsFinite(vertical)||!float.IsFinite(horizontal)||!float.IsFinite(down)||
                !float.IsFinite(fast)||down<=0||fast<=0) return -1;
            if(table==null || compiledDown!=down || compiledFast!=fast)
            {
                table=new Table(new[]{new Band(0,Keys.Idle,Keys.Land),new Band(down,Keys.Idle,Keys.Land)},
                    new[]{Keys.Idle,Keys.Land,Keys.Sprint},fast,Keys.Sprint);
                compiledDown=down; compiledFast=fast;
            }
            var decision=table.Resolve(horizontal,vertical,0,moving,null);
            if(decision.Reason!=Reason.Selected)return -1;
            return decision.Fast ? 4 : decision.Rule switch {1=>0,2=>1,4=>2,5=>3,_=>-1};
        }
        internal int Contact(Vector3 velocity,bool moving)
        {
            LastSpeed=new Vector2(velocity.y,new Vector2(velocity.x,velocity.z).magnitude);
            return Pick(LastSpeed.x,LastSpeed.y,moving);
        }
    }
}
