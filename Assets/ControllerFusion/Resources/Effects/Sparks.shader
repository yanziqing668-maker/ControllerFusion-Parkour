Shader "ControllerFusion/Sparks"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha One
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
                float f=saturate(1-dot(i.uv,i.uv));
                return float4(i.c.rgb,f*f*i.c.a);
            }
            ENDCG
        }
    }
}
