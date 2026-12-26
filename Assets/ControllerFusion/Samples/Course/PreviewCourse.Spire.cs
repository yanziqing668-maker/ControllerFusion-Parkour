using UnityEngine;

namespace ControllerFusion.Samples
{
    public sealed partial class PreviewCourse
    {
        private const int SpireWalls=7, WeaveIndex=3, WeaveSlot=8;
        private const float WeaveGap=12.5f, WeaveRadius=112f, WeaveDegrees=40f;
        private Vector3 weaveSpawn;
        private struct Span
        {
            public ArcPath Arc;
            public Vector3 Feed, Exit;
            public float Approach, Departure;
        }
        private readonly Span[] spans=new Span[SpireWalls];
        private GameObject originalFinish, spireRoot;
        private GameObject relayGate;
        private bool longCourse, inSpire;
        private int spireIndex;
        private float spireFloor;
        private string spireCue;
        private Vector3 goalPad, goalAxis;

        private void SelectSpire(bool practice,bool extended,bool weave)
        {
            longCourse=extended;
            inSpire=practice;
            spireIndex=weave ? WeaveIndex : 0;
            spireFloor=weave ? weaveSpawn.y : landing.y;
            originalFinish.SetActive(!extended);
            if (relayGate) relayGate.SetActive(!extended);
            if (extended) EnsureSpire();
            if (spireRoot) spireRoot.SetActive(extended);
        }

        private void EnsureSpire()
        {
            if (!spireRoot)
            {
                spireRoot=new GameObject("Spire / wall relay");
                Transform parent=circuitRoot.transform;
                spireRoot.transform.SetParent(parent,false);
                int first=parent.childCount;
                BuildSpire();
                while (parent.childCount>first)
                    parent.GetChild(first).SetParent(spireRoot.transform,false);
                BatchGuides(spireRoot.transform);
            }
        }

        // Both faces share one centre and angular coordinate, including during flight.
        private SwingBar BuildWeave(SwingBar feed,ref float yaw)
        {
            var left=BuildArc(WeaveSlot,feed,yaw,1,1,WeaveDegrees);
            var right=left;
            right.Side=-1;
            right.Radius-=WeaveGap;
            right=BuildFace(WeaveSlot+1,feed,right);
            var exit=ExitBar(right,out float departure,10.6f);
            spans[WeaveIndex]=new Span { Arc=left, Approach=yaw, Departure=departure,
                Feed=feed.transform.localPosition, Exit=exit.transform.localPosition };
            yaw=departure;
            return exit;
        }

        private void MarkWeave(ArcPath face)
        {
            void Zone(float from,float to,float height,bool last=false)
            {
                const int pieces=14;
                float step=(to-from)/pieces;
                for (int i=0;i<pieces;i++)
                {
                    float angle=(from+(i+.5f)*step)/WeaveRadius*Mathf.Rad2Deg;
                    float yaw=face.StartYaw+angle;
                    var at=face.Point(angle/WeaveDegrees)+Right(yaw)*(.025f*face.Side)+Vector3.up*height;
                    var strip=Block(last ? "Kick to bar" : "Cross now",at.x,at.y,at.z,
                        .025f,i==0 ? 6 : .7f,step*face.Radius/WeaveRadius+.02f);
                    strip.transform.localRotation=Quaternion.Euler(0,yaw,0);
                    Mark(strip,Gold);
                }
            }
            if (face.Side>0)
            {
                Zone(layout.ZoneLength-6,layout.ZoneLength,1.5f);
                Zone(3*layout.ZoneLength-6,3*layout.ZoneLength,5.5f);
            }
            else
            {
                Zone(2*layout.ZoneLength-6,2*layout.ZoneLength,3.5f);
                Zone(72,78,7.5f,true);
            }
        }

        private void BuildSpire()
        {
            // z is always measured from the latest landing lip, along its exit heading.
            Vector3 lip=landing;
            float yaw=finishYaw;
            Vector3 At(float z,float y=0,float x=0) => lip+Heading(yaw)*z+Vector3.up*y+Right(yaw)*x;

            GameObject Piece(string label,Vector3 point,float w,float h,float d,Color color,bool solid=true)
            {
                var part=Block(label,point.x,point.y,point.z,w,h,d);
                part.transform.localRotation=Quaternion.Euler(0,yaw,0);
                if (solid)
                {
                    if (skylineMaterial) part.GetComponent<Renderer>().sharedMaterial=skylineMaterial;
                    Tint(part,color);
                }
                else Mark(part,color);
                return part;
            }
            void Runway(float start,float end,float y,float width)
            {
                float mid=(start+end)*.5f;
                Piece("Suspended roof",At(mid,y-1.6f),width,3.2f,end-start,new Color(.38f,.46f,.62f,.77f));
                for (int s=-1;s<=1;s+=2)
                    Piece("Flight edge",At(mid,y+.009f,s*(width*.5f-.14f)),.16f,.014f,end-start,Ice,false);
                for (float z=start+3;z<end-1;z+=5)
                    Piece("Center",At(z,y+.01f),.12f,.012f,1.7f,Color.white,false);
            }
            void Line(float z,float y,float w,Color color) =>
                Piece("Cue",At(z,y+.012f),w,.018f,.82f,color,false);
            SwingBar Launch(float end,float y,float width)
            {
                Line(end-2.5f,y,width,Gold);
                var rod=Piece("Launch bar",At(end+2,y+2.36f),9,.1f,.1f,Color.magenta,false);
                var box=rod.GetComponent<BoxCollider>();
                box.isTrigger=true;
                box.enabled=true;
                PaintGrip(rod);
                var handle=rod.AddComponent<SwingBar>();
                handle.FreeSwing=true;
                return handle;
            }
            SwingBar Wall(int index,SwingBar feed,float side,bool outer=false)
            {
                // Quicker exchange on the first pair, long solo climb, short final kick.
                float degrees=index switch { 0 or 1 => 32f, 4 => 29f, 6 => 25f, _ => Sweep };
                var arc=BuildArc(index<WeaveIndex ? index+2 : index+1,feed,yaw,outer ? -side : side,side,degrees);
                var bar=ExitBar(arc,out float departure);
                spans[index]=new Span { Arc=arc, Approach=yaw, Departure=departure,
                    Feed=feed.transform.localPosition, Exit=bar.transform.localPosition };
                yaw=departure;
                return bar;
            }
            void Land(SwingBar bar,bool pivot)
            {
                var from=bar.transform.localPosition;
                if (pivot)
                {
                    from+=Heading(yaw)*12.8f;
                    Pole(from);
                    bar.FlightTarget=circuitRoot.transform.TransformPoint(from+Right(yaw)*.24f+Vector3.up*.2f);
                    bar.PreserveTransfer=true;
                }
                lip=from+Heading(yaw)*11.5f-Vector3.up*2.5f;
            }

            // Leave the original pole's landing area clear before narrowing to the first bar.
            // Leave room for the full pole landing roll before the next takeoff.
            Piece("Vault",At(layout.Vault,.45f),16,.9f,.42f,Gold);
            for (int s=-1;s<=1;s+=2)
                Piece("Gate",At(32,2,s*6),.55f,9,4,Ink);
            var first=Wall(0,Launch(SkylineLayout.FirstBar-2,0,10),-1);
            Land(Wall(1,first,1),false);

            // Low passage opens onto a climbable roof. The lip has a continuous face.
            Runway(0,SkylineLayout.UpperStep,0,15);
            var beam=Piece("Low passage",At(layout.UpperBeam,1.47f),15,.54f,2.6f,Ice);
            slideBeams[3]=beam.GetComponent<Renderer>();
            Line(layout.UpperBeam-4,0,15,Ice);
            Line(SkylineLayout.UpperStep-4,0,15,Gold);
            Runway(SkylineLayout.UpperStep,SkylineLayout.UpperBar-2,2.5f,12);
            Piece("Climb lip",At(SkylineLayout.UpperStep-.02f,2.4f),12,.18f,.025f,Ice,false);
            Piece("Roof rail",At(layout.UpperRail,2.95f),11,.9f,.42f,Gold);
            Land(Wall(2,Launch(SkylineLayout.UpperBar-2,2.5f,12),-1),true);

            // Broad pole catch, broken spine and a second step up to the last flight.
            Runway(0,SkylineLayout.SpineEdge,0,18);
            Line(SkylineLayout.SpineEdge-2,0,14,Gold);
            Runway(SkylineLayout.SpineEdge+3.5f,SkylineLayout.SpineStep,0,9);
            Line(SkylineLayout.SpineStep-4,0,9,Gold);
            Runway(SkylineLayout.SpineStep,SkylineLayout.SpineBar-2,2.5f,10);
            Piece("Climb lip",At(SkylineLayout.SpineStep-.02f,2.4f),10,.18f,.025f,Ice,false);
            weaveSpawn=At(SkylineLayout.SpineStep+2,2.52f);
            var relayBar=BuildWeave(Launch(SkylineLayout.SpineBar-2,2.5f,10),ref yaw);
            var fourth=Wall(4,relayBar,1);
            var fifth=Wall(5,fourth,1,true);
            Land(Wall(6,fifth,-1),true);

            goalPad=lip;
            goalAxis=Heading(yaw);
            Runway(0,LandingLength,0,LandingWidth);
            Line(FinishOffset,0,LandingWidth,Color.green);
            BuildFinish(At(FinishOffset),goalAxis);
            for (int s=-1;s<=1;s+=2)
            {
                Piece("Finish pillar",At(FinishOffset,4,s*11.3f),.55f,9,.55f,Ink);
                Piece("Finish light",At(FinishOffset-.3f,4,s*11.3f),.22f,8,.05f,Color.green,false);
            }
            Piece("Finish lintel",At(FinishOffset,8.5f),23,.35f,.45f,Color.green,false);
        }

        private void GuideSpire(Vector3 local, bool running)
        {
            // Advance only across the current bar plane. Later switchbacks may be
            // visible across the void, but cannot pick up the camera prematurely.
            if (spireIndex<SpireWalls)
            {
                var current=spans[spireIndex];
                if (Vector3.Dot(local-current.Exit,Heading(current.Departure))>=-.4f)
                    spireIndex++;
            }

            float yaw;
            if (spireIndex==SpireWalls)
            {
                yaw=spans[SpireWalls-1].Departure;
                spireFloor=goalPad.y;
                spireCue = SkylineCues.Goal;
            }
            else
            {
                var span=spans[spireIndex];
                yaw=span.Approach;
                float ahead=Vector3.Dot(span.Feed-local,Heading(yaw));
                spireFloor=span.Feed.y-5;
                if (ahead>0)
                {
                    spireCue = layout.RunwayCue(spireIndex, ahead);
                }
                else
                {
                    var arc=span.Arc;
                    float along = Vector3.Dot(local - arc.Point(0), Heading(yaw));
                    float u = arc.Progress(local);
                    float tangent = arc.StartYaw + arc.Sign * arc.Degrees * u;
                    var section = spireIndex == WeaveIndex ? ArcSection.Weave : ArcSection.Spire;
                    view.Follow(new ArcSample(section, yaw, tangent, span.Departure, along, u, arc.Sign * arc.Side < 0, running));
                    if (spireIndex==WeaveIndex)
                    {
                        float metres=u*WeaveRadius*WeaveDegrees*Mathf.Deg2Rad;
                        spireCue = layout.WeaveCue(metres);
                    }
                    else spireCue = SkylineCues.Wall(running, u, arc.Side);
                    return;
                }
            }
            view.Follow(yaw);
        }
    }
}
