Shader "ControllerFusion/Rush"
{
    Properties
    {
        _Rush ("Opening", Range(0,1)) = 0
        _Flow ("Focus, travel and impact", Vector) = (0,0,0,0)
    }
    SubShader
    {
        // POSITION encodes the screen edge, pair seed and filament index.
        Tags { "Queue"="Overlay-10" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Cull Off ZTest Always ZWrite Off
            Blend One OneMinusSrcAlpha
            ColorMask RGB
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Rush;
            float4 _Flow; // focus in NDC, integrated travel, signed release / landing impulse
            struct V
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                half2 light : TEXCOORD1;
            };

            V vert(appdata_base v)
            {
                V o;
                float2 uv = v.texcoord.xy;
                float2 edge = v.vertex.xy;
                float seed = frac(v.vertex.z);
                float echo = step(1.0, v.vertex.z);
                float kick = saturate(_Flow.w);
                float hit = saturate(-_Flow.w);
                float low = smoothstep(-.15, .9, -edge.y);
                float t = frac(_Flow.z * (.82 + .55 * frac(seed * 23.7)) + seed - .072 * echo);
                float envelope = smoothstep(0, .18, t) * (1 - smoothstep(.73, 1, t));
                float power = saturate(_Rush + .26 * kick);
                float lengthScale = (.11 + .19 * frac(seed * 13.1)) * (.51 + .67 * power + .52 * kick);
                lengthScale *= (1 - .48 * echo) * (1 - .48 * hit);
                // Accelerate toward the border. The long tapered tails stay outside the aim area.
                float inner = .72 - .16 * power - .075 * kick + .08 * echo + .115 * hit;
                float radius = lerp(inner, 1.08, t * (.55 + .45 * t)) + uv.y * lengthScale;
                float2 ray = edge - _Flow.xy;
                float2 normal = normalize(float2(-ray.y, ray.x) * _ScreenParams.yx);
                float width = max(1.45, _ScreenParams.y * .0035) * (.8 + .66 * frac(seed * 31.9));
                width *= (1 + .46 * kick + .45 * low * hit) * (1 - .34 * echo);
                float2 xy = _Flow.xy + ray * radius
                    + normal * ((uv.x * 2 - 1) * width * (.24 + .95 * uv.y)) / _ScreenParams.xy;
                o.pos = float4(xy, 0, 1);
                o.uv = uv;
                // A shorter neighbour appears above cruising speed. Let landing weight fall to the bottom.
                float strength = lerp(1, .66 * smoothstep(.38, .93, power), echo);
                strength *= lerp(1, .24 + 1.10 * low, hit);
                strength *= .56 + .39 * frac(seed * 47.3);
                o.light = half2(envelope * strength * power, kick);
                return o;
            }

            fixed4 frag(V i) : SV_Target
            {
                half x = abs(i.uv.x * 2 - 1);
                half head = smoothstep(0, .74, i.uv.y) * (1 - smoothstep(.84, 1, i.uv.y));
                half alpha = saturate(i.light.x * head * (1 - x) * 1.22);
                half core = saturate(1 - 1.55 * x);
                half3 ice = lerp(half3(.50,.91,1), half3(.86,.98,1), i.light.y);
                half3 tint = lerp(half3(.12,.48,.76), ice, core);
                return half4(tint * alpha, alpha * .90);
            }
            ENDCG
        }
    }
}
