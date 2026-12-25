Shader "Emberveil/Stylized"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [HDR] _Emission("Emission", Color) = (0,0,0,0)
        _TeamColor("Team Rim (a = strength)", Color) = (0,0,0,0)
        _Flash("Hit Flash (a = amount)", Color) = (1,1,1,0)
        _Rim("Rim Strength", Range(0,2)) = 0.6
        _Dissolve("Dissolve", Range(0,1)) = 0
        _Wind("Wind Sway", Range(0,1)) = 0
        [Toggle(_VERTEX_TINT)] _VertexTint("Multiply Vertex Colour", Float) = 0
        _Mark("Stencil Mark", Float) = 0
        _Veil("See-through", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "EmberveilLighting.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _Emission, _TeamColor, _Flash;
            half _Rim, _Dissolve, _Wind, _VertexTint, _Mark, _Veil;
        CBUFFER_END

        // Cloth follows the same gusts as grass and leaves. <hang> runs from 0 at the hem that holds it to 1 at its free end.
        float3 Sway(float3 positionWS, float hang)
        {
            if (_Wind <= 0.0) return positionWS;
            float t = _Time.y, gust = EvNoise(positionWS.xz * 0.11 - t * float2(0.55, 0.32));
            float wave = sin(t * 3.4 - hang * 3.6 + positionWS.x * 1.9 + positionWS.z * 1.4);
            float2 push = float2(0.75, -0.35) * (gust * 0.55 - 0.05) + float2(0.55, 0.85) * wave * (0.10 + 0.34 * gust);
            positionWS.xz += push * (_Wind * hang * (0.35 + 0.65 * hang) * 0.42);
            positionWS.y += dot(push, push) * _Wind * hang * 0.10;
            return positionWS;
        }

        void ClipDissolve(float3 positionWS)
        {
            if (_Dissolve > 0.001) clip(EvNoise(positionWS.xz * 5.0 + positionWS.y * 4.0) - _Dissolve);
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Stencil { Ref [_Mark] Pass Replace }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_vertex _VERTEX_TINT
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM
            #pragma multi_compile_fragment _ _EV_RICH _EV_ULTRA
            #pragma multi_compile_instancing

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half3 normalWS : TEXCOORD2; half3 tint : TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.positionWS = Sway(TransformObjectToWorld(v.positionOS.xyz), v.uv.y);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                #ifdef _VERTEX_TINT
                o.tint = v.color.rgb;
                #else
                o.tint = 1;
                #endif
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                ClipDissolve(i.positionWS);
                if (_Veil > 0.001)
                {
                    // An even dot pattern reads as see-through without the cost and sorting of real blending.
                    static const half4x4 pattern = { 0.03h,0.53h,0.16h,0.66h, 0.78h,0.28h,0.91h,0.41h, 0.22h,0.72h,0.09h,0.59h, 0.97h,0.47h,0.84h,0.34h };
                    uint2 cell = (uint2)i.positionCS.xy & 3;
                    clip(pattern[cell.y][cell.x] - _Veil);
                }
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb * i.tint;
                half3 normal = normalize(i.normalWS);
                half3 color = StylizedLight(albedo, i.positionWS, normal, _Rim);

                half edge = 1.0h - saturate(dot(GetWorldSpaceNormalizeViewDir(i.positionWS), normal));
                color += _TeamColor.rgb * _TeamColor.a * edge * edge;
                color += _Emission.rgb;
                color = lerp(color, _Flash.rgb, _Flash.a * (0.35h + 0.65h * edge));
                if (_Dissolve > 0.001)
                    color += half3(3.0h, 1.3h, 0.4h) * step(EvNoise(i.positionWS.xz * 5.0 + i.positionWS.y * 4.0), _Dissolve + 0.07);
                return half4(ApplyHaze(color, i.positionWS), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            float3 _LightDirection;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = Sway(TransformObjectToWorld(v.positionOS.xyz), v.uv.y);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.positionWS, normalWS, _LightDirection)));
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { ClipDissolve(i.positionWS); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = Sway(TransformObjectToWorld(v.positionOS.xyz), v.uv.y);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { ClipDissolve(i.positionWS); return i.positionCS.z; }
            ENDHLSL
        }
    }
}
