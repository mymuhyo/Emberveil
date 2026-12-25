Shader "Emberveil/Statue"
{
    // A hero carved in stone. It reads the hero's own painting as chisel work and shares its pictures, so a statue costs no memory.
    // Vertex colour: rgb = kind of stone, a = shade near the foot.
    Properties
    {
        [MainTexture] _BaseMap("Painting Of The Hero", 2D) = "white" {}
        [Normal] _DetailMap("Surface Detail", 2D) = "bump" {}
        _MaskMap("Metal, Shade, Glow, Smoothness", 2D) = "white" {}
        _Moss("Moss", Range(0,1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "EmberveilWorld.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half _Moss;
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
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM
            #pragma multi_compile_fragment _ _EV_RICH _EV_ULTRA
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_DetailMap); TEXTURE2D(_MaskMap);
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half3 normalWS : TEXCOORD2; half4 tangentWS : TEXCOORD3; half4 color : TEXCOORD4; half clear : TEXCOORD5; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.tangentWS = half4(TransformObjectToWorldDir(v.tangentOS.xyz), v.tangentOS.w);
                o.uv = v.uv;
                o.color = v.color;
                o.clear = CoversHero(o.positionWS, 1.0);
                return o;
            }
            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                ClipClear(i.clear, i.positionCS.xy);
                half3 paint = SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, i.uv, -0.5).rgb;
                half4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_BaseMap, i.uv);
                half3 detail = UnpackNormalScale(SAMPLE_TEXTURE2D(_DetailMap, sampler_BaseMap, i.uv), 1.7h);
                half3 smooth = normalize(i.normalWS) * (front ? 1.0h : -1.0h);
                half3 across = i.tangentWS.xyz, along = cross(smooth, across) * i.tangentWS.w;
                half3 normal = normalize(across * detail.x + along * detail.y + smooth * detail.z);
                // Dark paint becomes a deep cut, light paint polished stone.
                half cut = saturate(sqrt(dot(paint, half3(0.34h, 0.5h, 0.16h))) * 1.25h), grain = EvNoise(i.positionWS.xz * 6.0 + i.positionWS.y * 5.0) * 0.5h + EvNoise(i.positionWS.xy * 1.7) * 0.5h;
                half3 stone = i.color.rgb * lerp(0.14h, 0.78h, cut * cut * (3.0h - 2.0h * cut)) * (0.84h + 0.32h * grain);
                // Streaks of rain, and moss where it can hold on.
                stone *= 1.0h - 0.20h * smoothstep(0.45h, 0.75h, EvNoise(float2(i.positionWS.x * 5.0 + i.positionWS.z * 5.0, i.positionWS.y * 0.7)));
                half moss = saturate((smooth.y * 0.7h + normal.y * 0.3h - 1.25h + _Moss + grain * 0.5h) * 5.0h);
                stone = lerp(stone, half3(0.13h, 0.19h, 0.055h) * (0.7h + 0.7h * grain), moss * 0.85h);
                half sky = i.color.a * lerp(0.45h, 1.0h, mask.g);
                half3 color = WorldLight(stone, i.positionWS, normal, sky, 0.25h * (1.0h - moss)) + MawLight(stone, i.positionWS, normal);
                // Faces look toward the player and away from the sun. Light from the bright ground in front of them keeps them readable.
                color += stone * lerp(_EvShade.rgb, _EvRim.rgb, 0.5h) * (saturate(-normal.z * 0.9h + 0.2h) * saturate(1.0h - normal.y * 0.5h) * sky * 0.62h);
                return half4(ApplyHaze(color, i.positionWS), 1);
            }
            ENDHLSL
        }
        UsePass "Emberveil/Rock/ShadowCaster"
        UsePass "Emberveil/Rock/DepthOnly"
    }
}
