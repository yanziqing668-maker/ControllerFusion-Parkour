Shader "ControllerFusion/Sparks"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha One
            ColorMask RGB
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct V { float4 p:SV_POSITION; float2 uv:TEXCOORD0; float4 c:COLOR; };
            V vert(appdata_full v)
            {
                V o; o.p=UnityObjectToClipPos(v.vertex); o.uv=v.texcoord.xy*2-1; o.c=v.color; return o;
            }
            fixed4 frag(V i):SV_Target
            {
                // Keep the original round core for full-alpha bar contacts.
                half f = saturate(1 - dot(i.uv,i.uv));
                half2 d = abs(i.uv);
                half shard = saturate(1 - d.x - d.y);
                half shape = lerp(.38 * f * f + .95 * shard, f * f, step(.98, i.c.a));
                return half4(i.c.rgb, saturate(shape) * i.c.a);
            }
            ENDCG
        }
    }
}
