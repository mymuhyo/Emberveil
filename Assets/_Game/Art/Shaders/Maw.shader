Shader "Emberveil/Maw"
{
    // The slow whirl of cloud in the chasm of the Maw, and the spray where water falls into it.
    // uv: xy = corner of a spray puff, z = layer or phase, w = 0 cloud, 1 spray. Vertex colour a = strength.
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-40" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "EmberveilWorld.hlsl"
            struct Attributes { float4 positionOS : POSITION; float4 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half4 color : TEXCOORD2; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_BRANCH if (i.uv.w > 0.5)
                {
                    float t = _Time.y;
                    half n = EvNoise(i.uv.xy * 1.9 + float2(i.uv.z * 7.0, i.uv.z * 3.0 - t * 0.85)) * 0.6h + EvNoise(i.uv.xy * 4.1 + float2(i.uv.z * 3.0, -t * 1.5)) * 0.4h;
                    half a = smoothstep(1.0h, 0.05h, dot(i.uv.xy, i.uv.xy) + (n - 0.45h) * 1.1h) * i.color.a;
                    return half4(i.color.rgb * _EvCloudTint.rgb * a, a);
                }
                float layer = i.uv.z;
                half4 cloud = MawWhirl(i.positionWS.xz, layer);
                // The deeper a layer lies, the darker it is. Upper layers show only their high heads.
                half3 color = cloud.rgb * (0.30h + 0.35h * min(layer, 2.0));
                half a = i.color.a * lerp(smoothstep(0.10h + 0.12h * layer, 0.45h + 0.16h * layer, cloud.a), 1.0h, step(layer, 0.5));
                return half4(color * a, a);
            }
            ENDHLSL
        }
    }
}
