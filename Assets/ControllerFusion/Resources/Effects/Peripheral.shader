Shader "ControllerFusion/Peripheral"
{
 SubShader
 {
  Tags { "Queue"="Transparent-100" "RenderPipeline"="UniversalPipeline" }
  Pass
  {
   Cull Off ZWrite Off ZTest Always
   Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
   float _Rush;
   float4 Vert(float3 p:POSITION):SV_POSITION { return float4(p.xy*2,0,1); }
   half4 Frag(float4 pos:SV_POSITION):SV_Target
   {
     float2 uv=GetNormalizedScreenSpaceUV(pos);
     float2 r=uv-float2(.5,.52);
     float edge=smoothstep(.22,.56,length(r));
     clip(edge-.001);
     float2 stepUV=r*edge*_Rush*.011;
     half3 c=SampleSceneColor(uv-stepUV)+SampleSceneColor(uv-stepUV*2)+SampleSceneColor(uv-stepUV*3);
     return half4(c*(1-.105*edge)/3,edge*_Rush*.76);
   }
   ENDHLSL
  }
 }
}
