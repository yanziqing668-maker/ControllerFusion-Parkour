using UnityEngine;

namespace ControllerFusion.Samples
{
    public sealed partial class PreviewCourse
    {
        private const float WallRadius=48f, Sweep=38f, WallPace=10f;
        private static Vector3 Heading(float yaw) => Quaternion.Euler(0,yaw,0)*Vector3.forward;
        private static Vector3 Right(float yaw) => Quaternion.Euler(0,yaw,0)*Vector3.right;

        private struct ArcPath
        {
            public Vector3 Center;
            public float StartYaw, Sign, Side, Degrees, Radius;
            public WallTraversalSurface Surface;
            public float EndYaw => StartYaw+Sign*Degrees;
            public Vector3 Point(float u) => Center-Sign*Radius*Right(StartYaw+Sign*Degrees*u);
            public float Progress(Vector3 p)
            {
                Vector3 radial=Sign*(Center-p);
                float yaw=Mathf.Atan2(-radial.z,radial.x)*Mathf.Rad2Deg;
                return Mathf.Clamp01(Sign*Mathf.DeltaAngle(StartYaw,yaw)/Degrees);
            }
        }

        private ArcPath insideArc, outsideArc;
        private const float LandingWidth=22f, LandingLength=36f, FinishOffset=12f;
        private Vector3 landing, finishDirection;
        private float bridgeYaw, finishYaw;

        private void BuildRibbon()
        {
            var entry=Crossbar(CliffBar,Roof+2.36f);
            insideArc=BuildArc(0,entry,0,1);
            var bridge=ExitBar(insideArc,out bridgeYaw);
            outsideArc=BuildArc(1,bridge,bridgeYaw,-1);
            var last=ExitBar(outsideArc,out finishYaw);
            finishDirection=Heading(finishYaw);
            Vector3 pole=last.transform.localPosition+finishDirection*12.8f;
            Pole(pole);
            // A slight side bias gives the orbit a consistent handedness on both launches.
            last.FlightTarget=circuitRoot.transform.TransformPoint(pole+Right(finishYaw)*.24f+Vector3.up*.2f);
            last.PreserveTransfer=true;
            landing=pole+finishDirection*11.5f-Vector3.up*2.5f;
            var middle=landing+finishDirection*(LandingLength*.5f)-Vector3.up*1.5f;
            var pad=Block("Final landing",middle.x,middle.y,middle.z,LandingWidth,3,LandingLength);
            pad.transform.localRotation=Quaternion.Euler(0,finishYaw,0);
            PaintDeck(pad);
            var stripe=landing+finishDirection*FinishOffset;
            var finish=Block("Finish",stripe.x,stripe.y+.012f,stripe.z,LandingWidth,.02f,.8f);
            finish.transform.localRotation=pad.transform.localRotation;
            Mark(finish,Color.green);
            originalFinish=finish;
            relayGate=BuildFinish(stripe,finishDirection);
        }

        private ArcPath BuildArc(int slot,SwingBar feed,float approach,float sign,float side=1,float degrees=Sweep)
        {
            // Side mirrors the contact face independently of curvature.
            bool outer=sign*side<0;
            var origin=feed.transform.localPosition;
            var along=Heading(approach);
            var right=Right(approach);
            float yaw=approach+side*(outer ? 16f : 7f);
            float radius=slot==WeaveSlot ? WeaveRadius : WallRadius;
            Vector3 start=origin+along*(outer ? 8.2f : 9f)-right*side*(outer ? 1.28f : .9f);
            var arc=new ArcPath { Center=start+Right(yaw)*(sign*radius),StartYaw=yaw,
                Sign=sign,Side=side,Degrees=degrees,Radius=radius };
            // Aim beside the running face, several metres past the exposed leading cap.
            // The bar solves velocity from the real hand position for both release modes.
            float inset=(outer ? 3.5f : 3.2f)/radius*Mathf.Rad2Deg;
            Vector3 arrival=arc.Point(inset/degrees)+Right(yaw+sign*inset)*(.43f*side);
            feed.FlightTarget=circuitRoot.transform.TransformPoint(arrival+Vector3.up*.35f);
            feed.PreserveTransfer=true;
            return BuildFace(slot,feed,arc);
        }

        private ArcPath BuildFace(int slot,SwingBar feed,ArcPath arc)
        {
            float side=arc.Side, sign=arc.Sign, yaw=arc.StartYaw, degrees=arc.Degrees;
            bool outer=sign*side<0;
            bool weave=slot==WeaveSlot || slot==WeaveSlot+1;
            int count=weave ? 160 : 64;
            var vertices=new Vector3[(count+1)*4];
            var wallUV = new Vector2[vertices.Length];
            var triangles=new int[count*24+12];
            int index=0;
            void Quad(int a,int b,int c,int e)
            {
                triangles[index++]=a; triangles[index++]=b; triangles[index++]=c;
                triangles[index++]=a; triangles[index++]=c; triangles[index++]=e;
            }
            for(int i=0;i<=count;i++)
            {
                float u=i/(float)count;
                var edge=arc.Point(u)-arc.Center;
                var back=-Right(yaw+sign*degrees*u)*(.72f*side);
                int j=i*4;
                vertices[j]=edge-Vector3.up*5;
                vertices[j+1]=edge+Vector3.up*(weave ? 13 : 7);
                vertices[j+2]=vertices[j+1]+back;
                vertices[j+3]=vertices[j]+back;
                float metres = u * arc.Radius * degrees * Mathf.Deg2Rad;
                wallUV[j]=wallUV[j+3]=new Vector2(metres,0);
                wallUV[j+1]=wallUV[j+2]=new Vector2(metres,1);
                if(i==0) continue;
                for(int b=0;b<4;b++)
                {
                    int next=(b+1)%4;
                    Quad(j-4+b,j-4+next,j+next,j+b);
                }
            }
            Quad(3,2,1,0);
            Quad(count*4,count*4+1,count*4+2,count*4+3);
            if (side<0)
                for (int t=0;t<triangles.Length;t+=3)
                    (triangles[t],triangles[t+1])=(triangles[t+1],triangles[t]);
            var mesh=new Mesh {name="Suspended wall",vertices=vertices,uv=wallUV,triangles=triangles};
            bends[5+slot]=mesh;
            mesh.RecalculateNormals();
            var wall=new GameObject(outer ? "Outside wall" : "Inside wall"){layer=ground};
            wall.transform.SetParent(circuitRoot.transform,false);
            wall.transform.localPosition=arc.Center;
            wall.AddComponent<MeshFilter>().sharedMesh=mesh;
            wall.AddComponent<MeshRenderer>().sharedMaterial=skylineMaterial ? skylineMaterial : feed.GetComponent<Renderer>().sharedMaterial;
            wall.AddComponent<MeshCollider>().sharedMesh=mesh;
            var surface=wall.AddComponent<WallTraversalSurface>();
            surface.ConfigureBend(wall.transform.position,arc.Radius,Heading(arc.EndYaw),weave ? 2.65f : 3.65f*degrees/Sweep);
            surface.CruiseSpeed=WallPace;
            surface.DepartureVelocity=Heading(arc.EndYaw)*WallPace+Right(arc.EndYaw)*(1.5f*side)+Vector3.up*1.25f;
            // Distinguish the two weave faces without changing Skyline's marking selector (alpha).
            float gain = weave ? (side > 0 ? .88f : 1.12f) : 1f;
            Tint(wall, new Color(.36f * gain, .48f * gain, .68f * gain, .85f));
            arc.Surface=surface;
            if (weave)
            {
                // Aim at the opposite running line, accounting for curvature and both foot clearances.
                const float seconds = 1.08f;
                const float along = 9.2f;
                float targetRadius = arc.Radius - side * (WeaveGap - .45f);
                float chord = Mathf.Sqrt(targetRadius * targetRadius - along * along * seconds * seconds);
                surface.TransferSpeed = (side * (arc.Radius - chord) - .45f) / seconds;
                surface.TransferSeconds = seconds;
                surface.TransferAlong = along;
                MarkWeave(arc);
                return arc;
            }
            // Keep roughly five metres of gold even on short sprint walls.
            float segment=arc.Radius*degrees*Mathf.Deg2Rad/count;
            int goldStart=count-Mathf.RoundToInt(5f/segment);
            for(int i=goldStart;i<count;i++)
            {
                float u=(i+.5f)/count;
                float angle=yaw+sign*degrees*u;
                var pos=arc.Point(u)+Right(angle)*(.018f*side)+Vector3.up*1.3f;
                var cue=Block("Kick zone",pos.x,pos.y,pos.z,.015f,i==goldStart ? 5 : .6f,slot<2 ? .51f : segment+.012f);
                cue.transform.localRotation=Quaternion.Euler(0,angle,0);
                Mark(cue,Gold);
            }
            return arc;
        }



        private SwingBar ExitBar(ArcPath arc,out float yaw,float rise=4.9f)
        {
            yaw=arc.EndYaw+21*arc.Side;
            float distance=arc.Sign*arc.Side<0 ? 10f : 10.4f;
            var center=arc.Point(1)+Right(arc.EndYaw)*(.3f*arc.Side)+Heading(yaw)*distance+Vector3.up*rise;
            var bar=Block("Apex bar",center.x,center.y,center.z,9,.11f,.11f);
            bar.transform.localRotation=Quaternion.Euler(0,yaw,0);
            bar.GetComponent<Collider>().isTrigger=true;
            var handle=bar.AddComponent<SwingBar>();
            handle.FreeSwing=true;
            handle.WallCatch=true;
            arc.Surface.KickTarget=handle;
            PaintGrip(bar);
            return handle;
        }
    }
}
