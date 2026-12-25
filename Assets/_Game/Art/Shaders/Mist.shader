Shader "Emberveil/Mist"
{
    // Drifting mist, or a shaft of sunlight. Vertex colour a = strength. Shafts: uv x across, y up, z = phase.
    Properties
    {
        [NoScaleOffset] _Map("Clouds", 2D) = "gray" {}
        _Shaft("Shaft Of Light", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-30" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "EmberveilLighting.hlsl"
            TEXTURE2D(_Map); SAMPLER(sampler_Map);
            CBUFFER_START(UnityPerMaterial)
                float _Shaft;
            CBUFFER_END
            half _EvShafts; // strength of the sun shafts, set by WorldLook
            struct Attributes { float4 positionOS : POSITION; float4 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half4 color : TEXCOORD2; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv.xyz;
                o.color = v.color;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                if (_Shaft > 0.5)
                {
                    half across = i.uv.x * (1.0 - i.uv.x) * 4.0, along = smoothstep(0.0, 0.55, i.uv.y) * smoothstep(1.0, 0.45, i.uv.y);
                    half streak = 0.6 + 0.4 * EvNoise(float2(i.uv.x * 7.0 + i.uv.z * 9.0, t * 0.12 + i.uv.z));
                    half breath = 0.65 + 0.35 * sin(t * 0.35 + i.uv.z * 2.0);
                    return half4(i.color.rgb * (across * across * along * streak * breath * i.color.a * _EvShafts), 0);
                }
                half a = SAMPLE_TEXTURE2D(_Map, sampler_Map, i.positionWS.xz * 0.043 + float2(0.008, 0.003) * t + i.positionWS.y * 0.13).r;
                half b = SAMPLE_TEXTURE2D(_Map, sampler_Map, i.positionWS.xz * 0.071 - float2(0.005, 0.007) * t).r;
                half thick = smoothstep(0.22h, 0.75h, a * 0.6h + b * 0.5h) * i.color.a;
                half3 color = i.color.rgb * _EvHaze.rgb * lerp(half3(0.55h, 0.45h, 0.85h), half3(1.15h, 1.1h, 1.1h), smoothstep(0.25h, 0.75h, b));
                return half4(color * thick, thick);
            }
            ENDHLSL
        }
    }
}
