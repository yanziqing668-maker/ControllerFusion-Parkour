Shader "ControllerFusion/Skyline"
{
    Properties { _BaseColor ("Tint", Color) = (1,1,1,1) }
    SubShader
    {
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Surface { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float2 uv : TEXCOORD2; };
            float4 _BaseColor, _SkylineRunner;
            Surface vert(appdata_base v)
            {
                Surface o;
                o.pos = UnityObjectToClipPos(v.vertex);
                // Keep the sky at the far plane even at the corners of the course enclosure.
                if (_BaseColor.a < .1)
                {
                    #if defined(UNITY_REVERSED_Z)
                        o.pos.z = .00001 * o.pos.w;
                    #else
                        o.pos.z = .99999 * o.pos.w;
                    #endif
                }
                o.uv = v.texcoord.xy;
                o.world = mul(unity_ObjectToWorld,v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                return o;
            }
            float hash(float2 p)
            {
                float3 p3 = frac(float3(p.xyx)*.1031);
                p3 += dot(p3,p3.yzx+33.33);
                return frac((p3.x+p3.y)*p3.z);
            }
            float noise(float2 p)
            {
                float2 cell=floor(p), t=frac(p);
                t=t*t*(3-2*t);
                return lerp(lerp(hash(cell),hash(cell+float2(1,0)),t.x),
                    lerp(hash(cell+float2(0,1)),hash(cell+1),t.x),t.y);
            }
            float4 frag(Surface i) : SV_Target
            {
                float3 ray = i.world - _WorldSpaceCameraPos;
                float3 dir = normalize(ray);
                float3 sun = normalize(float3(.52,.24,1));
                float facing = saturate(dot(dir,sun));
                float3 sky = lerp(float3(.72,.285,.49),float3(.98,.58,.71),smoothstep(-.44,.015,dir.y));
                sky = lerp(sky,float3(.085,.22,.57),smoothstep(-.025,.48,dir.y));
                sky += float3(.25,.15,.09)*pow(facing,17);
                if (_BaseColor.a < .1)
                {
                    float2 p=dir.xz/max(dir.y+.085,.035)*float2(1.6,6.8)+_Time.y*float2(.014,.004);
                    float clouds=noise(p)*.57+noise(2.14*p)*.29+noise(p*5.1)*.14;
                    float coverage=smoothstep(.49,.74,clouds)*smoothstep(.01,.17,dir.y);
                    sky=lerp(sky,float3(1,.88,.71),coverage*.78);
                    sky+=float3(.65,.47,.27)*(pow(facing,260)+smoothstep(.9986,.99885,facing));
                    return float4(sky,1);
                }
                float3 n=normalize(i.normal);
                float3 grid=i.world/3;
                float3 dist=abs(frac(grid+.5)-.5);
                float3 seams=dist/max(fwidth(grid),.0001)+abs(n)*30;
                float seam=1-smoothstep(.15,1.1,min(seams.x,min(seams.y,seams.z)));
                float3 col=_BaseColor.rgb;
                if (_BaseColor.a>.8)
                {
                    float lit=saturate(dot(n,normalize(float3(-.48,1,-.4))));
                    float rim=pow(1-saturate(abs(dot(n,dir))),4);
                    float panel=hash(floor(grid.xz)+floor(grid.y)*float2(5,7));
                    col*=lerp(float3(.45,.49,.72),float3(.98,.92,.95),lit)*(.91+.13*panel);
                    // Cool recessed joints with a narrow light lip on the upper edge.
                    float bevel = 1-smoothstep(.6,2.6,min(seams.x,min(seams.y,seams.z)));
                    col*=1-.27*bevel;
                    col+=float3(.065,.09,.12)*seam + rim*float3(.035,.07,.11);
                    float sill=1-smoothstep(.013,.026,abs(frac(i.world.y/6)-.88));
                    col+=sill*(1-abs(n.y))*step(.9,_BaseColor.a)*float3(.03,.07,.105)*(1-smoothstep(14,65,length(ray)));
                    col+=float3(.21,.115,.065)*pow(saturate(dot(reflect(dir,n),sun)),28);
                }
                // Arc length in metres keeps the edge details consistent on different radii.
                if (_BaseColor.a>.8 && _BaseColor.a<.9)
                {
                    float edge=min(i.uv.y,1-i.uv.y);
                    float band=1-smoothstep(.018,.021,edge);
                    float dash=step(.48,frac(i.uv.x/1.2))*step(.023,edge)*(1-step(.027,edge));
                    float shade=smoothstep(0,.38,edge);
                    col*=.68+.32*shade;
                    float lane=abs(i.uv.y-.37);
                    float chevron=abs(frac((i.uv.x+lane*23)/7)-.5);
                    float mark=(1-smoothstep(.028,.039,chevron))*(1-smoothstep(.037,.042,lane));
                    col=lerp(col,float3(.08,.17,.32),band*.85);
                    col+=float3(.16,.56,.77)*(dash*.76+mark*.44+1-smoothstep(.003,.006,edge));
                }
                // Soft proximity shadow on the track and adjacent wall.
                float3 delta = i.world-_SkylineRunner.xyz;
                float3 contact = delta*float3(1.45,.92,1.45);
                col *= 1-.40*_SkylineRunner.w*saturate(1-dot(contact,contact))*saturate(1-dot(contact,contact));
                return float4(lerp(col,sky,smoothstep(35,205,length(ray))*.94),1);
            }
            ENDCG
        }
    }
}

