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
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct Surface
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float3 local : TEXCOORD3;
                half3 tint : COLOR0;
            };
            float4 _BaseColor, _SkylineRunner, _SoleL, _SoleR, _Chest;
            Surface vert(appdata_full v)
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
                o.local = v.vertex.xyz;
                #if defined(UNITY_COLORSPACE_GAMMA)
                    o.tint = v.color.rgb;
                #else
                    o.tint = GammaToLinearSpace(v.color.rgb);
                #endif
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
            // A distant, world-oriented silhouette behind the actual parallax geometry.
            // Integer subdivisions keep the seam closed at the back of the panorama.
            float cityBand(float turn, float elevation, float count, float seed)
            {
                float u = turn * count;
                float id = floor(u);
                float r = hash(float2(id, seed));
                float x = abs(frac(u) - .5);
                float width = .18 + .30 * hash(float2(id, seed+9));
                float top = -.10 + .145*r + .084*step(.925,r);
                float crown = .024 * step(x, width*.56) + .046 * step(x,.021) * step(.76,r);
                return (1 - smoothstep(width-.013,width+.013,x)) *
                    (1 - smoothstep(top+crown-.0015,top+crown+.0015,elevation));
            }
            float3 horizon(float3 sky, float3 dir, float facing)
            {
                float down = 1 - smoothstep(-.55,-.05,dir.y);
                sky = lerp(sky, float3(.22,.20,.43), down*.76);
                if (dir.y < .21 && dir.y > -.58)
                {
                    float turn = atan2(dir.x, dir.z)*.15915494 + .5;
                    float haze = smoothstep(-.57,-.14,dir.y) * (1-.72*pow(facing,12));
                    float back = cityBand(frac(turn+.23),dir.y,118,31);
                    float front = cityBand(frac(turn+.06),dir.y+.095,79,12);
                    sky = lerp(sky, float3(.56,.37,.62), .43 * back * haze);
                    sky = lerp(sky, float3(.29,.26,.51), .56 * front * haze);
                }
                return sky;
            }

            float footprint(float3 p, float3 center, float3 n)
            {
                float3 v = p - center;
                float normal = dot(v,n);
                float d = max(0,dot(v,v)-normal*normal);
                float w = saturate(1 - d*15 - normal*normal*9);
                return w*w;
            }
            float contactShade(float3 p, float3 n)
            {
                float3 baseDelta = p - _SkylineRunner.xyz;
                float wall = (1 - abs(n.y)) * _Chest.w;
                float falloff = saturate(abs(n.y) + wall);
                float3 core = baseDelta * float3(1.35,1.08,1.35);
                float soft = saturate(1 - dot(core,core));
                float3 upper = (p - _Chest.xyz) * float3(1.3,1.6,1.3);
                float shoulder = saturate(1-dot(upper,upper)) * wall;
                float shoe = max(footprint(p,_SoleL.xyz,n),footprint(p,_SoleR.xyz,n));
                return (soft*soft*.42 + shoulder*shoulder*.47 + shoe*.56) * falloff * _SkylineRunner.w;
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
                    sky = horizon(sky,dir,facing);
                    if (dir.y > .01)
                    {
                        float2 p=dir.xz/(dir.y+.085)*float2(1.6,6.8)+_Time.y*float2(.014,.004);
                        float clouds=noise(p)*.57+noise(2.14*p)*.29+noise(p*5.1)*.14;
                        float coverage=smoothstep(.49,.74,clouds)*smoothstep(.01,.17,dir.y);
                        sky=lerp(sky,float3(1,.88,.71),coverage*.78);
                    }
                    else if (dir.y < -.16)
                    {
                        float2 banks = (dir.xz/(-dir.y) + _WorldSpaceCameraPos.xz*.004) * float2(2,4);
                        float mist = noise(banks)*.7 + noise(2.8*banks)*.3;
                        sky = lerp(sky, float3(.84,.58,.78), smoothstep(.37,.86,mist)*(.48*smoothstep(.16,.6,-dir.y)));
                    }
                    sky+=float3(.65,.47,.27)*(pow(facing,260)+smoothstep(.9986,.99885,facing));
                    return float4(sky,1);
                }
                float range = length(ray);
                // Distant structures use baked per-face colour; no near-surface shading.
                if (_BaseColor.a > .64 && _BaseColor.a < .66)
                    return float4(lerp(i.tint, sky, .09 + .86*smoothstep(23,168,range)),1);
                float3 n=normalize(i.normal);
                // Grip rails use the same colliders, dimensions and offsets as the hands.
                if (_BaseColor.a > .69 && _BaseColor.a < .74)
                {
                    float u = abs(_BaseColor.a < .715 ? i.local.x : i.local.y);
                    float collar = smoothstep(.416,.422,u) - smoothstep(.463,.467,u);
                    float stripe = 1 - smoothstep(.003,.006,abs(u-.397));
                    float3 rail = _BaseColor.rgb * (.77 + .23 * n.y) + float3(.09,.018,.06);
                    rail = lerp(rail, float3(.065,.046,.16), collar);
                    rail += float3(.62,.7,.82) * (stripe + smoothstep(.488,.492,u));
                    return float4(lerp(rail,sky,smoothstep(27,105,range)*.91),1);
                }
                float3 grid=i.world/3;
                float3 dist=abs(frac(grid+.5)-.5);
                float3 seams=dist/max(fwidth(grid),.0001)+abs(n)*30;
                float seam=1-smoothstep(.15,1.1,min(seams.x,min(seams.y,seams.z)));
                float3 col=_BaseColor.rgb;
                if (_BaseColor.a>.76)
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
                // Local, continuous edge lighting for both straight and rotated runways.
                if (_BaseColor.a > .76 && _BaseColor.a < .79)
                {
                    float x = abs(i.local.x);
                    float edge = 1-smoothstep(.002,.006,abs(x-.444));
                    float tick = 1-smoothstep(.075,.115,abs(frac(i.local.z*18)-.5));
                    float fade = 1-smoothstep(10,48,range);
                    float panel = saturate(1 - abs(i.local.y-.31)*9);
                    col *= 1-.29*step(.432,x)*abs(n.y);
                    col += float3(.09,.52,.68)*fade*(edge*.65+step(.45,x)*tick*.44)*abs(n.y);
                    col += float3(.046,.28,.39)*panel*(1-abs(n.y));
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
                if (range < 15 && _BaseColor.a > .76)
                    col *= 1 - min(.69,contactShade(i.world,n));
                return float4(lerp(col,sky,smoothstep(35,205,range)*.94),1);
            }
            ENDCG
        }
    }
}

