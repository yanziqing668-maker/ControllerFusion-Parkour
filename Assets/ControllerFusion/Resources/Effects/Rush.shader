Shader "ControllerFusion/Rush"
{
    SubShader
    {
        Tags { "Queue"="Overlay-10" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZTest Always ZWrite Off Blend SrcAlpha One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Rush;
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float alpha:TEXCOORD1; };
            V vert(appdata_base v)
            {
                V o;
                // The source mesh contains narrow, radial strips. Only their outer ends cross the frame.
                float s = v.vertex.z;
                float t = frac(_Time.y * (1.4 + frac(s*37.1)*2.3 ) + s);
                float2 axis = v.vertex.xy;
                float2 side = float2(-axis.y,axis.x);
                float2 uv = v.texcoord.xy;
                float len = (.21 + .47*frac(s*17)) * (.46 + .54*_Rush);
                float radius = .44+.74*t+uv.y*len;
                float2 xy = axis*radius + side*(uv.x-.5)*(.0022+.0058*frac(s*51))*uv.y;
                o.pos=float4(xy.x,xy.y+.05,0,1);
                o.uv=uv;
                o.alpha = _Rush * smoothstep(0,.24,t)*(1-smoothstep(.72,1,t))*(.19+.64*frac(s*29));
                return o;
            }
            fixed4 frag(V i):SV_Target
            {
                float mask = saturate(1-abs(i.uv.x*2-1))*i.uv.y;
                return float4(.65,.91,1,i.alpha*mask);
            }
            ENDCG
        }
    }
}
