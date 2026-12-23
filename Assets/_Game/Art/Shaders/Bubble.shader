Shader "Emberveil/Bubble"
{
    // Shield shells: bright at the silhouette, clear in the middle, with slow drifting bands.
    Properties { [HDR] _Color("Colour", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+5" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha One ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "EmberveilLighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; };
            Varyings Vert(float4 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(normalOS);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half edge = pow(1.0h - saturate(dot(GetWorldSpaceNormalizeViewDir(i.positionWS), normalize(i.normalWS))), 2.5h);
                half band = 0.10h * smoothstep(0.7h, 1.0h, frac(i.positionWS.y * 0.8 - _Time.y * 0.5));
                return half4(_Color.rgb, saturate(edge * 0.9h + band + 0.05h) * _Color.a);
            }
            ENDHLSL
        }
    }
}
