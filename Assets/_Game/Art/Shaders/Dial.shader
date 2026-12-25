Shader "Emberveil/Dial"
{
    // Channels of light sunk into the floor of the Maw. The outer ring fills like a clock until the boss returns.
    // Other floors use it with a colour and a strength of their own.
    // uv: x = place around the ring from 0 to 1, y = 0 clock, 1 other lines, z = distance from the middle, w = place across the channel from 0 to 1.
    Properties
    {
        _Own("Own Light", Float) = 0
        _Lamp("Colour", Color) = (0.22,0.82,1,1)
        _Full("How Full The Clock Is", Range(0,1)) = 1
        _Lit("Strength", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Lamp;
            half _Own, _Full, _Lit;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "EmberveilWorld.hlsl"
            float4 _EvMawDial; // x = how full the clock is, y = light in the other lines, z = heat while the boss fights
            struct Attributes { float4 positionOS : POSITION; float4 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                bool own = _Own > 0.5h;
                half heat = own ? 0.0h : (half)_EvMawDial.z;
                half3 lamp = own ? _Lamp.rgb : lerp(half3(0.22h, 0.82h, 1.0h), half3(1.0h, 0.30h, 0.74h), heat);
                half full = own ? _Full : (half)_EvMawDial.x, lit, spark = 0;
                if (i.uv.y < 0.5)
                {
                    lit = full > 0.999h ? 1.0h : smoothstep(full + 0.004h, full - 0.004h, i.uv.x);
                    spark = full > 0.999h ? 0.0h : smoothstep(0.035h, 0.0h, full - i.uv.x) * lit;
                }
                else lit = own ? 1.0h : (half)_EvMawDial.y;
                if (own) { half strength = _Lit * (0.62h + 0.20h * _EvNight); lit *= strength; spark *= _Lit; }
                half wave = 0.80h + 0.20h * sin(_Time.y * (1.7 + 4.0 * heat) - i.uv.z * 1.6);
                Light sun = WorldSun(i.positionWS);
                half3 stone = half3(0.13h, 0.13h, 0.17h) * lerp(_EvShade.rgb, sun.color, 0.25h + 0.5h * sun.shadowAttenuation);
                // A bright thread runs in the middle of the groove and its light fades up the sides.
                half across = 1.0h - abs(i.uv.w * 2.0h - 1.0h), thread = smoothstep(0.42h, 0.85h, across), flow = 0.75h + 0.25h * EvNoise(float2(i.uv.x * 60.0 - _Time.y * 0.9, i.uv.z));
                half3 color = stone * (0.35h + 0.65h * (1.0h - across)) + lamp * (lit * wave * (across * across * 0.55h + thread * flow * 1.5h)) + lit * thread * (own ? 0.10h : 0.35h) + spark * 1.6h * across;
                return half4(ApplyHaze(color, i.positionWS), 1);
            }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 Vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half4 Frag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }
    }
}
