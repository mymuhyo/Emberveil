Shader "Emberveil/Indicator"
{
    // Ground markers for aiming, ranges, warnings and selection. The mesh is flat and bends over the ground here.
    Properties
    {
        [HDR] _Color("Colour", Color) = (1,1,1,1)
        [KeywordEnum(Circle, Line, Cone)] _Shape("Shape", Float) = 0
        _Fill("Fill Progress", Range(0,1)) = 1
        _HalfAngle("Cone Half Angle", Float) = 38
        _Soft("Inner Opacity", Range(0,1)) = 0.18
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _SHAPE_CIRCLE _SHAPE_LINE _SHAPE_CONE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Shape, _Fill, _HalfAngle, _Soft;
            CBUFFER_END
            // Set once by GroundHeight: xy = half size of the map, zw = 1 / size of the texture.
            TEXTURE2D(_EvHeightMap); SAMPLER(sampler_EvHeightMap);
            float4 _EvHeightMapSize;
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(positionOS.xyz);
                positionWS.y += SAMPLE_TEXTURE2D_LOD(_EvHeightMap, sampler_EvHeightMap, (positionWS.xz + _EvHeightMapSize.xy) * _EvHeightMapSize.zw, 0).r;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.uv = uv * 2.0 - 1.0;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float r = length(i.uv);
                half alpha;
                #if defined(_SHAPE_LINE)
                    half side = smoothstep(0.80, 0.90, abs(i.uv.x));
                    half tip = smoothstep(0.94, 0.98, i.uv.y);
                    half chevron = step(0.86, frac(i.uv.y * 3.0 - abs(i.uv.x) * 0.5 - _Time.y * 1.5));
                    alpha = max(max(side, tip), _Soft + chevron * 0.25) * smoothstep(-1.0, -0.4, i.uv.y);
                #elif defined(_SHAPE_CONE)
                    float angle = degrees(atan2(abs(i.uv.x), i.uv.y));
                    half inside = step(angle, _HalfAngle) * step(r, 1.0);
                    half border = max(smoothstep(0.93, 0.97, r), smoothstep(_HalfAngle - 2.5 / max(r, 0.15), _HalfAngle - 1.0, angle));
                    alpha = inside * max(border, _Soft);
                #else
                    half ring = smoothstep(0.90, 0.94, r) * step(r, 1.0);
                    half inner = step(r, _Fill) * (_Soft + 0.22 * r * r);
                    alpha = max(ring, inner) * step(r, 1.0);
                #endif
                return half4(_Color.rgb, saturate(alpha) * _Color.a);
            }
            ENDHLSL
        }
    }
}
