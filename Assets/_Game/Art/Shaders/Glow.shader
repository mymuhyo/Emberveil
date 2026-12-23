Shader "Emberveil/Glow"
{
    // Additive particles, trails and beams. The soft shape is computed, so no texture is needed.
    Properties
    {
        [HDR] _Color("Colour", Color) = (1,1,1,1)
        [KeywordEnum(Dot, Star, Ring, Streak, Smoke)] _Shape("Shape", Float) = 0
        [Enum(Additive,1,Blended,10)] _Dst("Blend", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha [_Dst] ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _SHAPE_DOT _SHAPE_STAR _SHAPE_RING _SHAPE_STREAK _SHAPE_SMOKE
            #include "EmberveilLighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Shape, _Dst;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv * 2.0 - 1.0;
                o.color = v.color * _Color;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float r = length(i.uv);
                half shape;
                #if defined(_SHAPE_STAR)
                    float2 a = abs(i.uv);
                    shape = saturate(0.06 / (a.x * a.y * 9.0 + 0.05) - 0.12) * saturate(1.0 - r);
                #elif defined(_SHAPE_RING)
                    shape = smoothstep(0.55, 0.85, r) * smoothstep(1.0, 0.88, r);
                #elif defined(_SHAPE_STREAK)
                    shape = saturate(1.0 - abs(i.uv.y)) * saturate(1.0 - abs(i.uv.y));
                #elif defined(_SHAPE_SMOKE)
                    shape = smoothstep(1.0, 0.1, r + (EvNoise(i.uv * 2.6 + i.color.a * 3.0) - 0.5) * 0.7) * 0.6;
                #else
                    shape = saturate(1.0 - r); shape *= shape;
                #endif
                return half4(i.color.rgb, saturate(shape) * i.color.a);
            }
            ENDHLSL
        }
    }
}
