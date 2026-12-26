Shader "ControllerFusion/Grapple"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Varyings { float4 vertex : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            Varyings vert(appdata_full input)
            {
                Varyings o;
                o.vertex = UnityObjectToClipPos(input.vertex);
                o.color = input.color;
                o.uv = input.texcoord;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half d = abs(2 * i.uv.y - 1);
                half3 core = lerp(half3(1,1,1), i.color.rgb, smoothstep(.05,.45,d));
                half3 color = lerp(core, i.color.rgb * .09, smoothstep(.58,.82,d));
                return half4(color, i.color.a * (1 - smoothstep(.86,1,d)));
            }
            ENDCG
        }
    }
}
