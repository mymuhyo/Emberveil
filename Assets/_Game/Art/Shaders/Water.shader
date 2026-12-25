Shader "Emberveil/Water"
{
    // The shallow river and the falls. uv: x across, y along a fall. Vertex colour r = 1 on falls.
    Properties
    {
        _Shallow("Shallow", Color) = (0.20,0.56,0.56,0.16)
        _Deep("Deep", Color) = (0.02,0.23,0.34,0.80)
        _Foam("Foam", Color) = (0.92,0.98,1,1)
        _Sky("Sky In The Water", Color) = (0.93,0.76,0.86,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-20" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _EV_RICH _EV_ULTRA
            #include "EmberveilWorld.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Deep, _Foam, _Sky;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float4 uv : TEXCOORD1; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = float4(v.uv, v.color.r, v.color.g);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.positionWS.xz;
                float t = _Time.y;
                Light sun = WorldSun(i.positionWS);
                half3 day = lerp(_EvShade.rgb * 1.1h, sun.color, 0.25h + 0.75h * sun.shadowAttenuation);

                // Falls: streaks running down, thinning into mist.
                half4 a = SAMPLE_TEXTURE2D(_EvWater, sampler_EvWater, float2(i.uv.x * 0.55, i.uv.y * 0.10 + t * 0.42));
                half4 b = SAMPLE_TEXTURE2D(_EvWater, sampler_EvWater, float2(i.uv.x * 0.93 + 0.4, i.uv.y * 0.16 + t * 0.60));
                half streak = saturate(a.b * 1.25h + b.b * 0.75h - 0.62h);
                half over = smoothstep(0.02h, 0.7h, i.uv.y);
                streak = lerp(0.45h + 0.3h * a.b, streak, over);
                // It leaves the lip as clear water and tears into white threads as it drops. A spring is thinner toward its sides (w = 1 there).
                half3 wetDay = lerp(day, _EvCloudTint.rgb, 0.35h);
                half4 fall = half4(lerp(_Deep.rgb * 1.5h + _Sky.rgb * 0.10h, _Foam.rgb * 1.08h, streak * (0.35h + 0.65h * over)) * wetDay, saturate(0.40h - 0.26h * over + streak * 1.1h) * smoothstep(7.0h, 1.0h, i.uv.y));
                fall.a *= smoothstep(1.0h, 0.45h, i.uv.w + (a.b - 0.4h) * 0.7h);

                // River: two sets of ripples sliding over each other toward the chasm.
                half4 wobble = SAMPLE_TEXTURE2D(_EvWater, sampler_EvWater, p * 0.23);
                float2 q = p + (wobble.rg - 0.5) * 0.9;
                float depth = max(i.positionWS.y - 0.25 * (GroundAt(q + 0.4) + GroundAt(q - 0.4) + GroundAt(q + float2(0.4, -0.4)) + GroundAt(q + float2(-0.4, 0.4))), 0.0);
                float2 flow = float2(0.02, 0.055) * t;
                half4 r1 = SAMPLE_TEXTURE2D(_EvWater, sampler_EvWater, p * 0.115 - flow), r2 = SAMPLE_TEXTURE2D(_EvWater, sampler_EvWater, p * 0.21 + float2(0.3, 0.1) - flow * 1.7);
                half2 ripple = (r1.rg + r2.rg - 1.0h);
                // Rings around the feet of heroes.
                half rings = 0;
                [unroll] for (int k = 0; k < 10; k++)
                {
                    float away = length(p - _EvHeroes[k].xz);
                    rings += saturate(1.0 - away * 0.55) * _EvHeroes[k].w * smoothstep(0.55, 1.0, sin(away * 9.0 - t * 7.0));
                }
                half3 normal = normalize(half3(ripple.x * 0.9h, 1.0h, ripple.y * 0.9h));
                half3 viewWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half deep = saturate(depth * 2.4h);
                half4 river = lerp(_Shallow, _Deep, deep * 0.75h);
                river.rgb *= day;
                half mirror = pow(1.0h - saturate(dot(viewWS, normal)), 2.5h);
                half gleam = saturate(mirror * 1.1h + ripple.y * 0.75h);
                river.rgb = lerp(river.rgb, _Sky.rgb * day, gleam * 0.30h);
                river.a = saturate(river.a + gleam * 0.12h);
                half2 fine = SAMPLE_TEXTURE2D(_EvWater, sampler_EvWater, p * 0.47 - flow * 2.4).rg + SAMPLE_TEXTURE2D(_EvWater, sampler_EvWater, p.yx * 0.61 + flow * 1.3).rg - 1.0h;
                half pullNear = _EvMawColor.a * smoothstep(17.0, 11.0, length(p - _EvMaw.xy));
                half3 sparkle = normalize(half3(fine.x + ripple.x * 0.5h, 0.9h, fine.y + ripple.y * 0.5h));
                half glint = smoothstep(0.975h, 0.998h, dot(sparkle, normalize(sun.direction + viewWS))) * sun.shadowAttenuation * step(0.55h, r2.a + wobble.a) * (1.0h - 0.8h * pullNear);
                river.rgb += sun.color * glint * 0.6h;
                river.a = saturate(river.a + glint * 0.6h);
                // Thin white threads show where the water runs.
                half thread = SAMPLE_TEXTURE2D(_EvWater, sampler_EvWater, p * float2(0.21, 0.055) + ripple * 0.05h - float2(0.0, 0.05) * t).b * SAMPLE_TEXTURE2D(_EvWater, sampler_EvWater, p * float2(0.13, 0.04) - float2(0.0, 0.033) * t).b;
                thread = smoothstep(0.30h, 0.62h, thread) * 0.24h;
                // Foam breathes along the shore, broken into patches.
                half wave = 0.5h + 0.5h * sin(t * 1.1 + r1.b * 9.0h + p.y * 0.8);
                half lace = smoothstep(0.25h, 0.60h, wobble.b + r2.b * 0.7h);
                half shore = smoothstep(0.085h + 0.03h * wave, 0.015h, depth) * (0.25h + 0.75h * lace);
                // The river quickens toward the chasm: long streaks run at the lip and break into foam.
                float2 toMaw = p - _EvMaw.xy;
                float reach = length(toMaw);
                half pull = _EvMawColor.a * smoothstep(13.6, 10.4, reach);
                float bearing = atan2(toMaw.y, toMaw.x);
                half rush = SAMPLE_TEXTURE2D(_EvWater, sampler_EvWater, float2(bearing * 2.6, reach * 0.085 + t * 0.20)).b * 0.6h + SAMPLE_TEXTURE2D(_EvWater, sampler_EvWater, float2(bearing * 4.3 + 0.3, reach * 0.13 + t * 0.31)).b * 0.55h;
                rush = smoothstep(0.92h - 0.26h * pull, 1.20h - 0.20h * pull, rush) * pull;
                half foam = saturate(max(max(max(shore * 0.85h, rings * 0.55h), thread), rush * 0.62h));
                // Only thick foam is white; its thin edges keep the colour of the water.
                river = lerp(river, half4(lerp(_Shallow.rgb * 1.5h, _Foam.rgb, smoothstep(0.15h, 0.75h, foam)) * day, 0.85h), foam);
                river.a *= smoothstep(0.0h, 0.03h, depth);

                half4 result = i.uv.z > 0.5 ? fall : river;
                #if defined(EV_RICH)
                result.rgb += SkillLight(_Shallow.rgb, i.positionWS, half3(0, 1, 0)) * 0.6h;
                #endif
                return half4(ApplyHaze(result.rgb, i.positionWS), result.a);
            }
            ENDHLSL
        }
    }
}
