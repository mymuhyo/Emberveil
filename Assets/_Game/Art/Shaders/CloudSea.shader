Shader "Emberveil/CloudSea"
{
    Properties
    {
        _Light("Light", Color) = (0.95,0.83,0.78,1)
        _Dark("Dark", Color) = (0.56,0.48,0.72,1)
        _Scale("Scale", Float) = 0.035
        _Speed("Drift", Float) = 0.5
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+50" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "EmberveilLighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Light, _Dark;
                float _Scale, _Speed;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float2 p : TEXCOORD0; };
            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.p = ws.xz;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float t = _Time.y * _Speed;
                float2 p = i.p * _Scale;
                float warp = EvNoise(p * 0.7 + t * 0.03);
                float n = EvNoise(p + warp * 1.6 + float2(t * 0.05, 0)) * 0.6 + EvNoise(p * 2.7 - float2(0, t * 0.08) + warp) * 0.28 + EvNoise(p * 6.1 + t * 0.06) * 0.12;
                // Stepped shading gives the clouds painted layers.
                half layers = smoothstep(0.30, 0.36, n) * 0.35 + smoothstep(0.46, 0.51, n) * 0.35 + smoothstep(0.60, 0.65, n) * 0.30;
                return half4(lerp(_Dark.rgb, _Light.rgb, layers), 1);
            }
            ENDHLSL
        }
    }
}
