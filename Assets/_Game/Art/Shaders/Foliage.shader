Shader "Emberveil/Foliage"
{
    // Leaves and blades. uv: xy = place on the leaf sheet, z = height above its own root, w = how easily it bends.
    // Vertex colour: rgb = colour, a = shade inside the plant.
    Properties
    {
        [NoScaleOffset] _Leaves("Leaves", 2D) = "white" {}
        [Toggle(_CUTOUT)] _Cutout("Cut Leaves Out", Float) = 0
        _Through("Light Through Leaves", Range(0,1)) = 0.45
        _Fade("Clears For Heroes Behind It", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        HLSLINCLUDE
        #include "EmberveilWorld.hlsl"
        TEXTURE2D(_Leaves); SAMPLER(sampler_Leaves);
        CBUFFER_START(UnityPerMaterial)
            half _Cutout, _Through, _Fade;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _CUTOUT
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM
            #pragma multi_compile_fragment _ _EV_RICH _EV_ULTRA
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half3 normalWS : TEXCOORD2; half4 color : TEXCOORD3; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                #if defined(_CUTOUT)
                o.positionWS = EvSway(TransformObjectToWorld(v.positionOS.xyz), v.uv.zw, false);
                #else
                o.positionWS = EvSway(TransformObjectToWorld(v.positionOS.xyz), v.uv.zw, true);
                #endif
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.color.a *= OpenSky(o.positionWS);
                // Leaves between the camera and a hero open up.
                float clear = _Fade > 0.0 ? CoversHero(o.positionWS, 1.3) : 0.0;
                o.uv = float3(v.uv.xy, clear * _Fade);
                return o;
            }
            half4 Frag(Varyings i, half front : VFACE) : SV_Target
            {
                half3 color = i.color.rgb;
                #if defined(_CUTOUT)
                half4 leaf = SAMPLE_TEXTURE2D(_Leaves, sampler_Leaves, i.uv.xy);
                clip(leaf.a - 0.4h);
                color *= leaf.rgb * 2.0h;
                #endif
                ClipClear(i.uv.z, i.positionCS.xy);
                half3 normal = normalize(i.normalWS);
                Light sun = WorldSun(i.positionWS);
                half facing = dot(normal, sun.direction);
                half lit = smoothstep(-0.35h, 0.65h, facing) * sun.shadowAttenuation;
                half up = normal.y * 0.5h + 0.5h;
                half3 shade = (_EvShade.rgb * (0.55h + 0.75h * up) + _EvBounce.rgb * (1.0h - up)) * i.color.a;
                half3 result = color * lerp(shade, sun.color * (0.6h + 0.4h * i.color.a), lit);
                // Sun shining through thin leaves toward the viewer.
                half3 viewWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half behind = pow(saturate(dot(viewWS, -normalize(sun.direction + normal * 0.4h))), 3.0h);
                result += color * half3(1.15h, 1.1h, 0.45h) * ((behind + 0.18h) * _Through * sun.shadowAttenuation * i.color.a);
                #if defined(EV_RICH)
                result += SkillLight(color, i.positionWS, normal);
                #endif
                return half4(ApplyHaze(result, i.positionWS), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _CUTOUT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(float4 positionOS : POSITION, float3 normalOS : NORMAL, float4 uv : TEXCOORD0)
            {
                Varyings o;
                float3 ws = EvSway(TransformObjectToWorld(positionOS.xyz), uv.zw, false);
                o.positionCS = TransformWorldToHClip(ApplyShadowBias(ws, _LightDirection, _LightDirection));
                #if UNITY_REVERSED_Z
                o.positionCS.z = min(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                o.positionCS.z = max(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.uv = uv.xy;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                #if defined(_CUTOUT)
                clip(SAMPLE_TEXTURE2D(_Leaves, sampler_Leaves, i.uv).a - 0.4h);
                #endif
                return 0;
            }
            ENDHLSL
        }
    }
}
