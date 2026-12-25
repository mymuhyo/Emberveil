Shader "Emberveil/Pool"
{
    // The water of a healing spring: a bright pool with a jet that falls into it. Upright faces are the jet.
    Properties
    {
        _BaseColor("Colour", Color) = (0.2,0.85,0.75,1)
        [HDR] _Emission("Glow", Color) = (0.2,0.9,0.8,1)
        _Full("Full", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "EmberveilWorld.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _Emission;
                half _Full;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 positionOS : TEXCOORD1; half up : TEXCOORD2; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.positionOS = v.positionOS.xyz;
                o.up = v.normalOS.y;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                Light sun = WorldSun(i.positionWS);
                half3 day = lerp(_EvShade.rgb * 1.1h, sun.color, 0.35h + 0.65h * sun.shadowAttenuation);
                if (i.up < 0.4h)
                {
                    half a = SAMPLE_TEXTURE2D(_EvWater, sampler_EvWater, float2(i.positionOS.x * 0.9, i.positionOS.y * 0.12 + t * 0.55)).b;
                    half b = SAMPLE_TEXTURE2D(_EvWater, sampler_EvWater, float2(i.positionOS.x * 1.7 + 0.4, i.positionOS.y * 0.2 + t * 0.8)).b;
                    half streak = saturate(a * 1.1h + b * 0.8h - 0.45h);
                    clip(streak + _Full * 1.2h - 1.05h);
                    half3 fall = lerp(_BaseColor.rgb * 0.9h, half3(0.93h, 1.0h, 0.98h), streak) * day + _Emission.rgb * 0.10h;
                    return half4(ApplyHaze(fall, i.positionWS), 1);
                }
                float2 p = i.positionOS.xz;
                float away = length(p);
                half4 r1 = SAMPLE_TEXTURE2D(_EvWater, sampler_EvWater, p * 0.24 + t * float2(0.013, -0.03)), r2 = SAMPLE_TEXTURE2D(_EvWater, sampler_EvWater, p * 0.43 - t * float2(0.02, 0.035));
                half2 ripple = r1.rg + r2.rg - 1.0h;
                // Rings run outward from where the jet lands.
                float land = length(p - float2(0.0, 0.62));
                half rings = smoothstep(0.35, 1.0, sin(land * 13.0 - t * 6.5)) * saturate(1.0 - land * 0.75) * _Full;
                half depth = smoothstep(1.15, 0.2, away + ripple.x * 0.12h);
                half web = smoothstep(0.52h, 0.80h, r1.b * 0.6h + r2.b * 0.6h);
                half3 color = lerp(_BaseColor.rgb * 0.95h, _BaseColor.rgb * _BaseColor.rgb * 0.55h, depth) * day;
                color += _Emission.rgb * (0.06h + 0.22h * web * _Full);
                half3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half3 normal = normalize(half3(ripple.x * 1.3h, 1.0h, ripple.y * 1.3h));
                half glint = smoothstep(0.955h, 0.995h, dot(normal, normalize(sun.direction + view))) * sun.shadowAttenuation;
                half foam = saturate(smoothstep(1.00, 1.22, away + ripple.y * 0.16h) * 0.55h + rings * 0.55h + smoothstep(0.34, 0.12, land) * 0.7h * _Full);
                color = lerp(color, half3(0.90h, 1.0h, 0.97h) * day, foam * (0.25h + 0.75h * _Full)) + sun.color * glint * 0.5h;
                return half4(ApplyHaze(color, i.positionWS), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 Vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half4 Frag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }
    }
}
