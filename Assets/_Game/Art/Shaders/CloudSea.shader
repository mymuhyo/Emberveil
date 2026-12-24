Shader "Emberveil/CloudSea"
{
    // Two drifting layers of painted cloud over a deep violet gap, lit from the sun's side.
    Properties
    {
        _Map("Height (r), Light (g)", 2D) = "gray" {}
        _Light("Light", Color) = (0.95,0.83,0.78,1)
        _Middle("Middle", Color) = (0.78,0.64,0.80,1)
        _Dark("Dark", Color) = (0.56,0.48,0.72,1)
        _Deep("Deep", Color) = (0.28,0.24,0.50,1)
        _Scale("Scale", Float) = 0.0125
        _Speed("Drift", Float) = 0.0035
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+50" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _EV_RICH _EV_ULTRA
            #include "EmberveilLighting.hlsl"
            TEXTURE2D(_Map); SAMPLER(sampler_Map);
            CBUFFER_START(UnityPerMaterial)
                float4 _Map_ST;
                half4 _Light, _Middle, _Dark, _Deep;
                float _Scale, _Speed;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float4 uv : TEXCOORD0; };
            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                // The lower layer shifts with the camera, which reads as depth between the two.
                float2 parallax = _WorldSpaceCameraPos.xz * 0.35;
                o.uv = float4(ws.xz * _Scale + _Time.y * _Speed, (ws.xz + parallax) * _Scale * 0.62 + float2(0.37, 0.11) - _Time.y * _Speed * float2(0.4, 0.7));
                return o;
            }
            half3 Shade(half2 c)
            {
                half3 color = lerp(_Dark.rgb, _Middle.rgb, smoothstep(0.30h, 0.48h, c.g));
                return lerp(color, _Light.rgb, smoothstep(0.52h, 0.68h, c.g) * smoothstep(0.1h, 0.5h, c.r));
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half2 low = SAMPLE_TEXTURE2D(_Map, sampler_Map, i.uv.zw).rg, high = SAMPLE_TEXTURE2D(_Map, sampler_Map, i.uv.xy).rg;
                half3 lowShade = Shade(low), highShade = Shade(high);
                #if defined(EV_RICH)
                // Compare the height a step toward the sun: rising sides catch the light, far sides fall into shade.
                const float2 sunward = float2(-0.022, 0.026);
                half highSide = high.r - SAMPLE_TEXTURE2D(_Map, sampler_Map, i.uv.xy + sunward).r;
                half lowSide = low.r - SAMPLE_TEXTURE2D(_Map, sampler_Map, i.uv.zw + sunward).r;
                highShade = highShade * (1.0h + clamp(highSide * 2.2h, -0.45h, 0.35h)) + _Light.rgb * saturate(highSide * 1.6h) * 0.30h;
                lowShade *= 1.0h + clamp(lowSide * 2.0h, -0.45h, 0.35h);
                // The upper layer throws its shadow on the lower one.
                lowShade *= 1.0h - 0.34h * smoothstep(0.12h, 0.34h, SAMPLE_TEXTURE2D(_Map, sampler_Map, i.uv.xy + float2(-0.034, 0.04)).r);
                #endif
                half3 color = lerp(_Deep.rgb, lowShade * half3(0.72h, 0.70h, 0.84h), smoothstep(0.04h, 0.22h, low.r));
                // A soft dark edge under the upper layer separates it from the lower one.
                color *= 1.0h - 0.18h * smoothstep(0.02h, 0.14h, high.r);
                color = lerp(color, highShade, smoothstep(0.14h, 0.24h, high.r));
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
