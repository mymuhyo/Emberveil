Shader "Emberveil/Ground"
{
    // Isle surfaces. Vertex colour: r = path, g = plaza, b = edge wear, a = cliff depth.
    Properties
    {
        _Grass("Grass", Color) = (0.4,0.65,0.35,1)
        _GrassDeep("Deep Grass", Color) = (0.25,0.48,0.36,1)
        _Path("Path", Color) = (0.85,0.72,0.54,1)
        _PathEdge("Path Edge", Color) = (0.69,0.54,0.38,1)
        _Plaza("Plaza", Color) = (0.79,0.73,0.82,1)
        _Cliff("Cliff", Color) = (0.42,0.35,0.49,1)
        _CliffDeep("Deep Cliff", Color) = (0.23,0.19,0.34,1)
        _Dawn("Dawn Inlay", Color) = (0.2,0.7,0.9,1)
        _Dusk("Dusk Inlay", Color) = (0.94,0.33,0.25,1)
        [NoScaleOffset] _Detail("Patches, Strokes, Cobbles, Shade", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "EmberveilLighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Grass, _GrassDeep, _Path, _PathEdge, _Plaza, _Cliff, _CliffDeep, _Dawn, _Dusk;
        CBUFFER_END
        TEXTURE2D(_Detail); SAMPLER(sampler_Detail);
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM
            #pragma multi_compile_fragment _ _EV_RICH _EV_ULTRA
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; half4 mask : TEXCOORD2; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.mask = v.color;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.positionWS.xz;
                half broad = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, p * 0.021).r;
                half4 near = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, p * 0.115);
                half fine = near.g, cobble = near.b, shade = near.a;

                half3 ground = lerp(_GrassDeep.rgb, _Grass.rgb, smoothstep(0.15h, 0.85h, broad * 0.65h + fine * 0.35h));
                ground *= 0.86h + 0.26h * fine;

                // Packed earth, with old paving showing through along the middle of the lane.
                half path = i.mask.r + (fine - 0.5h) * 0.30h;
                half3 earth = _Path.rgb * (0.84h + 0.26h * fine);
                half paved = smoothstep(0.62h, 0.95h, i.mask.r) * smoothstep(0.28h, 0.52h, broad + (shade - 0.5h) * 0.5h);
                half3 stones = lerp(_Path.rgb, _Plaza.rgb, 0.35h + 0.4h * shade) * (0.80h + 0.30h * shade) * lerp(0.62h, 1.0h, cobble);
                earth = lerp(earth, stones, paved);
                ground = lerp(ground, _PathEdge.rgb, smoothstep(0.32h, 0.44h, path));
                ground = lerp(ground, earth, smoothstep(0.46h, 0.60h, path));

                // Base plazas: rings of slabs around the Core, with two glowing inlays in the team's colour.
                float2 fromCore = float2(abs(p.x) - 62.0, p.y);
                float d = length(fromCore);
                float ring = d / 1.55, turn = atan2(fromCore.y, fromCore.x) * 0.159155;
                float segments = 6.0 + 6.0 * floor(ring), along = (turn + 0.5) * segments + 0.5 * floor(ring);
                float2 edges = abs(frac(float2(ring, along)) - 0.5);
                half gap = max(smoothstep(0.455h, 0.485h, edges.x), smoothstep(0.5h - 0.05h * segments / (6.283h * max(d, 1.0) ), 0.5h, edges.y));
                half tone = EvHash(floor(float2(ring, fmod(along, segments))) + 3.0);
                half3 slabs = _Plaza.rgb * (0.80h + 0.22h * tone + 0.12h * fine) * (1.0h - 0.42h * gap);
                half base = step(d, 14.5);
                half3 paving = _Plaza.rgb * (0.78h + 0.30h * shade) * lerp(0.6h, 1.0h, cobble);
                half3 plaza = lerp(paving, slabs, base);
                half inlay = base * (smoothstep(0.16h, 0.10h, abs(d - 4.65h)) + smoothstep(0.20h, 0.13h, abs(d - 10.85h)));
                half3 team = p.x < 0.0 ? _Dawn.rgb : _Dusk.rgb;
                plaza = lerp(plaza, team, saturate(inlay));
                half onPlaza = smoothstep(0.42h, 0.55h, i.mask.g + (fine - 0.5h) * 0.12h);
                ground = lerp(ground, plaza, onPlaza);
                ground *= 1.0h - 0.30h * i.mask.b;

                // Rock sides with horizontal strata.
                half strata = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, float2((p.x + p.y) * 0.015, i.positionWS.y * 0.11)).r;
                half3 rock = lerp(_Cliff.rgb, _CliffDeep.rgb, saturate(i.mask.a + (strata - 0.5h) * 0.5h));
                half side = smoothstep(0.72h, 0.5h, i.normalWS.y);
                half3 color = StylizedLight(lerp(ground, rock, side), i.positionWS, normalize(i.normalWS), 0.12h);
                color += team * (saturate(inlay) * onPlaza * (0.55h + 0.15h * sin(_Time.y * 1.6)));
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
            float4 Vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half4 Frag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }
    }
}
