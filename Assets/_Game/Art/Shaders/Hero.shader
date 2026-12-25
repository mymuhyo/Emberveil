// Detailed characters: painted colour, fine surface detail, metal and glow. Everything else uses Stylized.
Shader "Emberveil/Hero"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [Normal] _DetailMap("Surface Detail", 2D) = "bump" {}
        _MaskMap("Metal, Shade, Glow, Smoothness", 2D) = "white" {}
        _DetailStrength("Detail Strength", Range(0,2)) = 1
        _Shine("Shine", Range(0,2)) = 1
        // Heroes are small on screen and seen from above, so their paint runs from bright at the head to dark at the feet.
        _TopLight("Brightness At Head", Range(0,4)) = 2.3
        _FootLight("Brightness At Feet", Range(0,4)) = 1.15
        _Tall("Height In Metres", Float) = 2.55
        _Vivid("Colour Strength", Range(0,3)) = 1.55
        [HDR] _GlowColor("Glow", Color) = (3,1.2,0.35,1)
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [HDR] _Emission("Emission", Color) = (0,0,0,0)
        _TeamColor("Team Rim (a = strength)", Color) = (0,0,0,0)
        _Flash("Hit Flash (a = amount)", Color) = (1,1,1,0)
        _Rim("Rim Strength", Range(0,2)) = 0.6
        _Dissolve("Dissolve", Range(0,1)) = 0
        _Mark("Stencil Mark", Float) = 0
        _Veil("See-through", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "EmberveilLighting.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_DetailMap); TEXTURE2D(_MaskMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _Emission, _TeamColor, _Flash, _GlowColor;
            half _Rim, _Dissolve, _Mark, _Veil, _DetailStrength, _Shine, _TopLight, _FootLight, _Tall, _Vivid;
        CBUFFER_END

        void ClipDissolve(float3 positionWS)
        {
            if (_Dissolve > 0.001) clip(EvNoise(positionWS.xz * 5.0 + positionWS.y * 4.0) - _Dissolve);
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            Stencil { Ref [_Mark] Pass Replace }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM
            #pragma multi_compile_fragment _ _EV_RICH _EV_ULTRA
            #pragma multi_compile_instancing

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half3 normalWS : TEXCOORD2; half4 tangentWS : TEXCOORD3; half paint : TEXCOORD4; UNITY_VERTEX_INPUT_INSTANCE_ID };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.paint = lerp(_FootLight, _TopLight, saturate(v.positionOS.y / _Tall));
                o.tangentWS = half4(TransformObjectToWorldDir(v.tangentOS.xyz), v.tangentOS.w * GetOddNegativeScale());
                return o;
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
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
                half3 albedo = SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, i.uv, -0.6).rgb * _BaseColor.rgb;
                albedo = max(0, lerp(dot(albedo, half3(0.30h, 0.59h, 0.11h)), albedo, _Vivid));
                // Brighten without washing out: light tones move less than dark ones.
                albedo = albedo * i.paint / (1.0h + albedo * (i.paint - 1.0h));
                half4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_BaseMap, i.uv);
                half3 detail = UnpackNormalScale(SAMPLE_TEXTURE2D(_DetailMap, sampler_BaseMap, i.uv), _DetailStrength);
                half3 smooth = normalize(i.normalWS) * (front ? 1.0h : -1.0h);
                half3 across = i.tangentWS.xyz, along = cross(smooth, across) * i.tangentWS.w;
                half3 normal = normalize(across * detail.x + along * detail.y + smooth * detail.z);
                half3 color = HeroLight(albedo, mask, i.positionWS, normal, _Rim, _Shine) + _GlowColor.rgb * mask.b;

                half edge = 1.0h - saturate(dot(GetWorldSpaceNormalizeViewDir(i.positionWS), normal));
                // The outline already shows the team, so only the very edge is tinted.
                color += _TeamColor.rgb * (_TeamColor.a * 0.45h * edge * edge * edge * edge);
                color += _Emission.rgb;
                color = lerp(color, _Flash.rgb, _Flash.a * (0.35h + 0.65h * edge));
                if (_Dissolve > 0.001)
                    color += half3(3.0h, 1.3h, 0.4h) * step(EvNoise(i.positionWS.xz * 5.0 + i.positionWS.y * 4.0), _Dissolve + 0.07);
                // Whoever is drawn is seen, so fog never lies on a body.
                return half4(ClearHaze(color, i.positionWS), 1);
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
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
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
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { ClipDissolve(i.positionWS); return i.positionCS.z; }
            ENDHLSL
        }
    }
}
