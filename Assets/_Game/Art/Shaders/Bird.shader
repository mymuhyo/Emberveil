Shader "Emberveil/Bird"
{
    // Small birds, drawn many at a time. The mesh is spread flat: uv.x is how far out on a wing a point lies, negative on the left.
    Properties { [HideInInspector] _Dummy("Unused", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "EmberveilLighting.hlsl"
            UNITY_INSTANCING_BUFFER_START(PerBird)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Pose)   // x = how high the wings are raised, y = 1 when they are folded, z = brightness
            UNITY_INSTANCING_BUFFER_END(PerBird)
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; half3 color : TEXCOORD2; };
            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float4 pose = UNITY_ACCESS_INSTANCED_PROP(PerBird, _Pose);
                float3 p = v.positionOS.xyz, n = v.normalOS;
                float out_ = abs(v.uv.x), side = sign(v.uv.x);
                if (out_ > 0.001)
                {
                    // The tip lags behind the shoulder, so the wing bends.
                    float turn = pose.x * (1.0 - 0.45 * out_), s, c;
                    sincos(turn, s, c);
                    float3 spread = float3(side * (0.045 + out_ * c), 0.03 + out_ * s, p.z);
                    float3 folded = float3(side * (0.098 - 0.05 * out_), 0.055 - 0.05 * out_, p.z * 0.6 - out_ * 0.40 + 0.03);
                    p = lerp(spread, folded, pose.y);
                    n = normalize(lerp(float3(-side * s, c, 0), float3(side * 0.8, 0.6, 0), pose.y));
                }
                Varyings o;
                o.positionWS = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(n);
                o.color = v.color.rgb * pose.z;
                return o;
            }
            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 normal = normalize(i.normalWS);
                Light sun = GetMainLight();
                half lit = smoothstep(-0.2h, 0.6h, dot(normal, sun.direction));
                half3 color = i.color * lerp(_EvShade.rgb * 1.25h, sun.color, lit);
                return half4(ApplyHaze(color, i.positionWS), 1);
            }
            ENDHLSL
        }
    }
}
