Shader "Emberveil/CloudSea"
{
    // The surface of the sea of cloud. Its painting lives in EmberveilWorld.hlsl, because rocks that sink into it need it too.
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+50" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "EmberveilWorld.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; float2 at : TEXCOORD0; };
            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.at = ws.xz;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return half4(SeaOfCloud(i.at), 1); }
            ENDHLSL
        }
    }
}
