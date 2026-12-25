Shader "Emberveil/Motes"
{
    // Petals by day and fireflies by night. uv: xy = corner, z = phase, w = 1 for a firefly.
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+20" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "EmberveilLighting.hlsl"
            half _EvNight; // 0 by day, 1 by night
            struct Attributes { float4 positionOS : POSITION; float4 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 uv : TEXCOORD0; half4 color : TEXCOORD1; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 at = TransformObjectToWorld(v.positionOS.xyz);
                float t = _Time.y, phase = v.uv.z * 6.2831;
                float2 corner = v.uv.xy;
                half show; float size;
                if (v.uv.w > 0.5)
                {
                    at += float3(sin(t * 0.5 + phase), 0.4 * sin(t * 0.8 + phase * 2.0), cos(t * 0.37 + phase)) * 1.1;
                    half blink = saturate(sin(t * 1.4 + phase * 3.0) * 1.4 - 0.1);
                    show = _EvNight * blink; size = 0.20;
                    corner *= size;
                }
                else
                {
                    // Petals fall slowly on the wind, vanish near the ground and start again.
                    float life = frac(t * 0.045 + v.uv.z);
                    at += float3(life * 5.0 + sin(t * 0.9 + phase) * 0.5, (0.5 - life) * 3.4, -life * 2.4 + cos(t * 0.7 + phase) * 0.4);
                    show = smoothstep(0.0, 0.12, life) * smoothstep(1.0, 0.85, life) * (1.0 - 0.7 * _EvNight); size = 0.075;
                    float turn = t * 1.6 + phase, tip = 0.35 + 0.65 * abs(cos(t * 2.1 + phase * 2.0));
                    corner = float2(cos(turn) * corner.x - sin(turn) * corner.y * tip, sin(turn) * corner.x + cos(turn) * corner.y * tip) * size;
                }
                at += UNITY_MATRIX_V[0].xyz * corner.x + UNITY_MATRIX_V[1].xyz * corner.y;
                o.positionCS = show > 0.01 ? TransformWorldToHClip(at) : float4(0, 0, 0, 0);
                o.uv = v.uv.xyw;
                o.color = half4(v.color.rgb, show);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half d = dot(i.uv.xy, i.uv.xy);
                if (i.uv.z > 0.5) { half glow = saturate(1.0h - d); return half4(i.color.rgb * ((glow * glow * 0.45h + smoothstep(0.10h, 0.02h, d) * 2.2h) * i.color.a), 0); }
                // A petal: two arcs meeting in a point.
                half leaf = smoothstep(1.0h, 0.8h, abs(i.uv.x) * 1.7h + i.uv.y * i.uv.y);
                half a = leaf * i.color.a;
                return half4(i.color.rgb * lerp(0.75h, 1.0h, i.uv.y * 0.5h + 0.5h) * a, a);
            }
            ENDHLSL
        }
    }
}
