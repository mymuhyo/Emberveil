Shader "Emberveil/Glow"
{
    // Particles, trails and beams. The soft shape is computed, so no texture is needed.
    // Cover darkens what lies behind before light is added, so colours stay strong on bright ground.
    Properties
    {
        [HDR] _Color("Colour", Color) = (1,1,1,1)
        [KeywordEnum(Dot, Star, Ring, Streak, Smoke, Slash, Scorch, Shadow)] _Shape("Shape", Float) = 0
        _Cover("Cover", Range(0,1)) = 0.5
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _SHAPE_DOT _SHAPE_STAR _SHAPE_RING _SHAPE_STREAK _SHAPE_SMOKE _SHAPE_SLASH _SHAPE_SCORCH _SHAPE_SHADOW
            #include "EmberveilLighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Shape, _Cover;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 uv : TEXCOORD0; half4 color : COLOR; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(positionWS);
                #if defined(_SHAPE_RING) || defined(_SHAPE_SCORCH)
                // Shapes that lie on the ground are tested a little closer to the camera, so a slope does not cut them.
                float4 nearer = TransformWorldToHClip(positionWS + GetWorldSpaceNormalizeViewDir(positionWS) * 0.7);
                o.positionCS.z = nearer.z / nearer.w * o.positionCS.w;
                #endif
                // z is the particle's age from 0 to 1, for the shapes that change over time.
                o.uv = float3(v.uv.xy * 2.0 - 1.0, v.uv.z);
                o.color = v.color * _Color;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float r = length(i.uv.xy);
                half shape, core = 0;
                #if defined(_SHAPE_STAR)
                    float2 a = abs(i.uv.xy);
                    shape = saturate(0.06 / (a.x * a.y * 9.0 + 0.05) - 0.12) * saturate(1.0 - r);
                #elif defined(_SHAPE_RING)
                    shape = smoothstep(0.55, 0.85, r) * smoothstep(1.0, 0.88, r);
                #elif defined(_SHAPE_STREAK)
                    shape = saturate(1.0 - abs(i.uv.y)) * saturate(1.0 - abs(i.uv.y));
                #elif defined(_SHAPE_SMOKE)
                    shape = smoothstep(1.0, 0.1, r + (EvNoise(i.uv.xy * 2.6 + i.color.a * 3.0) - 0.5) * 0.7) * 0.6;
                #elif defined(_SHAPE_SLASH)
                    // The blade sweeps along x and leaves a tail that thins toward the inner edge.
                    float along = i.uv.x * 0.5 + 0.5, across = i.uv.y * 0.5 + 0.5, head = i.uv.z * 1.9;
                    half behind = head - along;
                    half tail = smoothstep(0.0, 0.05, behind) * saturate(1.0 - behind / 0.95);
                    half ends = smoothstep(0.0, 0.18, along) * smoothstep(1.0, 0.90, along);
                    half streaks = 0.62 + 0.38 * EvNoise(float2(along * 3.0, across * 9.0));
                    half blade = smoothstep(1.0 - tail * ends, 1.02, across + 0.02) * smoothstep(1.0, 0.94, across);
                    shape = saturate(blade * streaks * 1.5) * tail;
                    core = smoothstep(0.55, 0.9, across) * smoothstep(1.0, 0.95, across) * tail * tail;
                #elif defined(_SHAPE_SCORCH)
                    // Burnt ground with cracks that glow at first and cool down.
                    float turn = atan2(i.uv.y, i.uv.x);
                    half ragged = EvNoise(float2(turn * 2.4 + 9.0, i.color.r * 7.0)) * 0.34;
                    half crack = smoothstep(0.86, 0.98, 1.0 - abs(EvNoise(float2(turn * 3.6 + 3.0, r * 2.2)) - 0.5) * 2.0) * smoothstep(1.0, 0.3, r + ragged);
                    half burnt = smoothstep(0.95, 0.35, r + ragged) * 0.62 * smoothstep(1.0, 0.6, i.uv.z);
                    half heat = crack * saturate(1.0 - i.uv.z * 1.7);
                    return half4(half3(0.05, 0.03, 0.08) * burnt + i.color.rgb * heat * 1.6, burnt * (1.0 - heat));
                #elif defined(_SHAPE_SHADOW)
                    half dark = smoothstep(1.0, 0.35, r) * i.color.a;
                    return half4(i.color.rgb * dark, dark);
                #else
                    shape = saturate(1.0 - r); shape *= shape;
                #endif
                shape = saturate(shape);
                #if defined(_SHAPE_RING)
                    core = shape * shape * shape * 0.35h;
                #elif !defined(_SHAPE_SMOKE)
                    core = max(core, shape * shape * shape);
                #endif
                half amount = shape * i.color.a;
                // White-hot middle, coloured edge.
                half3 color = lerp(i.color.rgb, max(i.color.rgb, 1.25h), core * 0.7h);
                return half4(color * amount, amount * _Cover);
            }
            ENDHLSL
        }
    }
}
