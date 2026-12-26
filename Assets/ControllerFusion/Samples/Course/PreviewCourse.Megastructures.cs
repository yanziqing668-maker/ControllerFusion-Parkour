using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ControllerFusion.Samples
{
    public sealed partial class PreviewCourse
    {
        // Local to the circuit. The bridges cross below the running line, not at bar height.
        private void BuildMegastructures()
        {
            if (!skylineMaterial) return;
            var city=new DistrictMesh();
            // Tower arguments: x, z, roof elevation, width, crown style (terrace, fin, split).
            // Viaduct arguments: two tower centres in XZ, then deck elevation.
            city.Tower(-36,178,8,18,1);
            city.Tower(-45,224,43,25,2);
            city.Tower(16,236,-8,22,0);
            city.Tower(44,261,28,18,2);
            city.Tower(80,266,-2,14,1);
            city.Tower(69,312,55,30,2);
            city.Tower(25,153,-10,12,0);
            city.Tower(45,175,-5,16,1);
            city.Tower(75,174,32,19,2);
            city.Tower(107,196,22,15,1);
            city.Tower(150,211,-2,23,0);
            city.Tower(118,138,49,28,2);
            city.Tower(178,163,56,32,1);
            city.Tower(176,240,42,15,2);
            city.Viaduct(-36,178,16,236,-24);
            city.Viaduct(45,175,16,236,-35);
            city.Viaduct(75,174,107,196,5);
            city.Viaduct(80,266,107,196,-16);
            city.Viaduct(118,138,178,163,21);
            city.Viaduct(150,211,176,240,-18);
            Publish("Ribbon / cantilever docks");

            city.Tower(105,304,34,19,2);
            city.Tower(132,348,6,18,0);
            city.Tower(179,369,44,20,1);
            city.Tower(184,286,5,15,0);
            city.Tower(211,269,54,28,2);
            city.Tower(232,310,4,12,1);
            city.Tower(264,311,38,17,2);
            city.Tower(221,398,10,24,0);
            city.Tower(294,350,13,15,1);
            city.Tower(325,334,65,26,2);
            city.Tower(305,390,47,18,1);
            city.Tower(349,421,76,31,2);
            city.Viaduct(105,304,184,286,-14);
            city.Viaduct(179,369,232,310,-8);
            city.Viaduct(221,398,294,350,-17);
            city.Viaduct(264,311,325,334,18);
            city.Viaduct(305,390,349,421,34);
            Publish("Rise / interchange");

            city.Tower(232,437,50,18,2);
            city.Tower(298,449,17,16,0);
            city.Tower(216,493,20,24,1);
            city.Tower(243,530,64,14,2);
            city.Tower(208,562,82,28,1);
            city.Tower(320,478,59,17,2);
            city.Tower(319,508,18,12,1);
            city.Tower(355,530,30,22,0);
            city.Tower(392,493,79,32,2);
            city.Tower(269,580,31,23,0);
            city.Tower(304,608,25,19,1);
            city.Tower(265,649,77,26,2);
            city.Viaduct(232,437,298,449,4);
            city.Viaduct(216,493,320,478,-9);
            city.Viaduct(243,530,269,580,18);
            city.Viaduct(269,580,355,530,8);
            city.Viaduct(319,508,355,530,1);
            city.Viaduct(304,608,357,625,10);
            Publish("Weave / lower bridges");

            city.Tower(357,625,76,19,2);
            city.Tower(393,618,32,15,1);
            city.Tower(410,551,69,18,2);
            city.Tower(449,566,39,22,0);
            city.Tower(475,525,91,30,1);
            city.Tower(473,613,82,21,2);
            city.Tower(403,668,97,24,2);
            city.Tower(435,693,42,17,0);
            city.Tower(483,657,40,16,1);
            city.Tower(506,685,94,20,2);
            city.Tower(437,747,108,32,1);
            city.Tower(508,742,46,24,0);
            city.Tower(550,619,102,29,2);
            city.Tower(347,693,58,25,1);
            city.Viaduct(357,625,410,551,16);
            city.Viaduct(393,618,449,566,22);
            city.Viaduct(403,668,473,613,28);
            city.Viaduct(483,657,506,685,20);
            city.Viaduct(435,693,483,657,12);
            city.Viaduct(437,747,508,742,27);
            city.Viaduct(473,613,550,619,48);
            Publish("Summit / high pylons");

            void Publish(string label) => PublishScenery(city.Bake(label));
        }

        private GameObject PublishScenery(Mesh mesh)
        {
            guideMeshes.Add(mesh);
            var block=new GameObject(mesh.name);
            block.transform.SetParent(circuitRoot.transform,false);
            block.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=block.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=skylineMaterial;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.Off;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            Tint(block,new Color(1,1,1,.65f));
            return block;
        }

        private GameObject BuildFinish(Vector3 line, Vector3 direction)
        {
            if (!skylineMaterial) return null;
            var geometry=new DistrictMesh(1024);
            geometry.Finish();
            var gate=PublishScenery(geometry.Bake("Skyline / timing gate"));
            gate.transform.localPosition=line;
            gate.transform.localRotation=Quaternion.LookRotation(direction);
            return gate;
        }

        // Independent faces carry the light gradient in sRGB. Reuse the buffers across districts.
        private sealed class DistrictMesh
        {
            private readonly List<Vector3> vertices;
            private readonly List<Color32> colors;
            private readonly List<int> triangles;

            public DistrictMesh(int capacity=8192)
            {
                vertices=new List<Vector3>(capacity);
                colors=new List<Color32>(capacity);
                triangles=new List<int>(capacity*3/2);
            }
            private static readonly Color32 Glass=new Color32(68,79,118,255);
            private static readonly Color32 Alloy=new Color32(142,154,187,255);
            private static readonly Color32 Cap=new Color32(202,190,211,255);
            private static readonly Color32 Mist=new Color32(159,132,172,255);
            private static readonly Color32 Frost=new Color32(145,211,233,255);
            private static readonly Color32 Blush=new Color32(239,182,193,255);
            private static readonly Vector3 Up=Vector3.up;

            public Mesh Bake(string label)
            {
                var mesh=new Mesh { name=label };
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles,0);
                mesh.UploadMeshData(true);
                vertices.Clear();
                colors.Clear();
                triangles.Clear();
                return mesh;
            }

            private static Color32 Shade(Color32 c,float s) =>
                new Color32((byte)(c.r*s),(byte)(c.g*s),(byte)(c.b*s),255);

            private void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 low,Color32 high)
            {
                int i=vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                colors.Add(low); colors.Add(low); colors.Add(high); colors.Add(high);
                triangles.Add(i); triangles.Add(i+1); triangles.Add(i+2);
                triangles.Add(i); triangles.Add(i+2); triangles.Add(i+3);
            }

            // Offset top and base independently for flared supports and cantilevers.
            private void Shell(Vector3 foot,Vector3 head,Vector3 x,Vector3 z,Color32 low,Color32 high,
                float baseScale=1)
            {
                var a=foot-(x+z)*baseScale;
                var b=foot+(z-x)*baseScale;
                var c=foot+(x+z)*baseScale;
                var d=foot+(x-z)*baseScale;
                var e=head-x-z;
                var f=head-x+z;
                var g=head+x+z;
                var h=head+x-z;
                Face(a,b,f,e,low,high);
                Face(b,c,g,f,Shade(low,.82f),Shade(high,.82f));
                Face(c,d,h,g,Shade(low,.66f),Shade(high,.66f));
                Face(d,a,e,h,Shade(low,.86f),Shade(high,.86f));
                Face(e,f,g,h,high,Color32.Lerp(high,Cap,.48f));
                var underside=Shade(low,.64f);
                Face(d,c,b,a,underside,underside);
            }

            // A split arch leaves the diving camera a clear view through the timing plane.
            // All of the markings and pylons are part of one mesh, without physics proxies.
            public void Finish()
            {
                var mint=new Color32(67,255,193,255);
                var white=new Color32(240,255,252,255);
                var dark=new Color32(29,35,72,255);
                var right=Vector3.right;
                var forward=Vector3.forward;
                void Stripe(Vector3 start,Vector3 end,float width,Color32 paint)
                {
                    var half=Vector3.Cross(Up,end-start).normalized*(.5f*width);
                    Face(start-half,start+half,end+half,end-half,paint,paint);
                }
                for (int s=-1;s<=1;s+=2)
                {
                    var foot=right*(6.4f*s);
                    var elbow=foot+Up*4.6f;
                    var tip=right*(4.2f*s)+Up*6.8f;
                    Shell(foot,elbow,right*.43f,forward*.42f,dark,Glass,1.36f);
                    Shell(elbow,tip,right*.43f,forward*.42f,Glass,Alloy);
                    Shell(tip,tip+Up*.44f,right*.43f,forward*.42f,mint,white);
                    var light=forward*.426f;
                    Shell(foot-light*1.36f,elbow-light,right*.18f,forward*.045f,mint,white);
                    Shell(elbow-light,tip-light,right*.18f,forward*.045f,white,mint);
                    var baseLamp=foot+right*(s*1.25f)+forward*.7f;
                    Shell(baseLamp,baseLamp+Up*3.7f,right*.24f,forward*.32f,Glass,mint);
                    // Projected down the runway, pairs of arrows lead into a checkered band.
                    var lane=right*(s*2.35f)+Up*.026f;
                    Stripe(lane-forward*11.8f,lane-forward*.55f,.095f,white);
                    Stripe(lane+forward*.55f,lane+forward*9,.095f,mint);
                    for (int i=0;i<4;i++)
                    {
                        var arrow=lane-forward*(2.2f+2.7f*i);
                        Stripe(arrow+right*s*2,arrow+right*s*.18f+forward*.96f,.32f,mint);
                    }
                }
                for (int i=-12;i<12;i++)
                {
                    var tile=right*((i+.5f)*.44f)+Up*.028f;
                    Stripe(tile-forward*.89f,tile-forward*.45f,.44f,(i&1)==0 ? dark : white);
                    Stripe(tile+forward*.45f,tile+forward*.89f,.44f,(i&1)==0 ? white : dark);
                }
            }

            public void Tower(float x,float z,float top,float width,int style)
            {
                // Alternate the long axis and keep the roof steps asymmetric.
                Vector3 u=(int)(x+z)%2==0 ? Vector3.right : Vector3.forward;
                Vector3 v=Vector3.Cross(u,Up);
                Vector3 p=new Vector3(x,top,z);
                Color32 light=style==1 ? Blush : Frost;
                Color32 stone=style==0 ? Alloy : Color32.Lerp(Glass,Alloy,.55f);
                void Part(float y0,float y1,float a,float b,float w,float depth,Color32 color)
                {
                    var at=p+width*(u*a+v*b);
                    Shell(at+Up*y0,at+Up*y1,u*(w*width*.5f),v*(depth*width*.5f),color,color);
                }

                // Taper into the haze. A recessed glass storey separates the cap from the shaft.
                var ledge=p-Up*12;
                Shell(p-Up*(162+top),ledge,u*(width*.46f),v*(width*.40f),Mist,stone,.73f);
                Shell(ledge,p-Up*9,u*(width*.55f),v*(width*.48f),Glass,Alloy,.80f);
                Part(-9,-6,0,0,.88f,.80f,Glass);
                Part(-7.3f,-6.86f,0,0,.90f,.82f,light);
                Part(-6,0,0,0,1.06f,.94f,stone);
                Part(0,.48f,0,0,1.09f,.97f,Cap);
                Part(.48f,2.1f,-.13f,.04f,.62f,.65f,Glass);
                Part(2.1f,2.6f,-.13f,.04f,.63f,.66f,Alloy);

                // Stacked service bays on two elevations, with an uninterrupted vertical spine.
                for (int i=0;i<5;i++)
                {
                    float y=-16-i*4.2f;
                    float span=width*(i==3 ? .27f : .51f);
                    var paint=i==1 || i==4 ? light : Glass;
                    float depth=width*.40f*(1+.27f*(y+12)/(150+top));
                    for (int s=-1;s<=1;s+=2)
                    {
                        var start=p+Up*y+s*(v*(depth+.055f)-u*width*.29f);
                        var end=start+s*u*span;
                        Face(start,end,end+Up*.48f,start+Up*.48f,paint,paint);
                    }
                }
                if (style==0) return;
                Part(-49,6,.39f,-.32f,.20f,.38f,Glass);
                Part(-34,5,.39f,-.52f,.043f,.025f,light);
                Part(-43,-13,-.46f,0,.075f,.56f,Alloy);
                if (style==1) return;

                // An open slot above the roof, framed by two fins and an offset lintel.
                Part(.48f,15,-.36f,-.24f,.14f,.36f,Alloy);
                Part(6,12,.39f,-.32f,.20f,.38f,Glass);
                Part(10,12,.01f,-.31f,.73f,.23f,stone);
                Part(9.7f,10,0,-.31f,.59f,.21f,Blush);
                Part(15,21,-.38f,-.26f,.028f,.04f,Glass);
            }

            public void Viaduct(float ax,float az,float bx,float bz,float y)
            {
                var a=new Vector3(ax,y,az);
                var b=new Vector3(bx,y,bz);
                var middle=(a+b)*.5f;
                var run=(b-a)*.5f;
                var across=Vector3.Cross(Up,run).normalized;
                Shell(middle-Up*3,middle,across*2.5f,run,Glass,Alloy);
                Shell(middle,middle+Up*.32f,across*2.7f,run,Blush,Blush);
                // Paired, raked knees carry the span into the two shafts.
                for (int s=-1;s<=1;s+=2)
                {
                    var foot=middle+s*run*.88f-Up*16;
                    var head=middle+s*run*.51f-Up*3;
                    Shell(foot,head,across*1.6f,run*.10f,Glass,Alloy,.72f);
                }
            }
        }
    }
}
