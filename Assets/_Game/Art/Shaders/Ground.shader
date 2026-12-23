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
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "EmberveilLighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Grass, _GrassDeep, _Path, _PathEdge, _Plaza, _Cliff, _CliffDeep;
        CBUFFER_END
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
                half broad = EvNoise(p * 0.16), fine = EvNoise(p * 1.3), grain = EvNoise(p * 4.5);

                half3 ground = lerp(_GrassDeep.rgb, _Grass.rgb, smoothstep(0.25h, 0.75h, broad * 0.7h + fine * 0.3h));
                ground *= 0.94h + 0.10h * step(0.62h, grain);

                // Worn earth path with a ragged border and scattered lighter stones.
                half path = i.mask.r + (fine - 0.5h) * 0.35h;
                half3 earth = _Path.rgb * (0.92h + 0.12h * fine);
                earth = lerp(earth, _Plaza.rgb, 0.45h * smoothstep(0.70h, 0.76h, EvNoise(p * 2.1 + 17.0)));
                ground = lerp(ground, _PathEdge.rgb, smoothstep(0.36h, 0.46h, path));
                ground = lerp(ground, earth, smoothstep(0.48h, 0.58h, path));

                // Offset stone slabs for the base plazas.
                float2 slab = p * 0.55;
                slab.x += 0.5 * fmod(abs(floor(slab.y)), 2.0);
                float2 cell = abs(frac(slab) - 0.5);
                half gap = smoothstep(0.44h, 0.48h, max(cell.x, cell.y));
                half3 plaza = _Plaza.rgb * (0.86h + 0.18h * EvHash(floor(slab))) * (1.0h - 0.35h * gap);
                ground = lerp(ground, plaza, smoothstep(0.42h, 0.55h, i.mask.g + (fine - 0.5h) * 0.12h));
                ground *= 1.0h - 0.22h * i.mask.b;

                // Rock sides with horizontal strata.
                half strata = EvNoise(float2(i.positionWS.y * 1.7, (p.x + p.y) * 0.22));
                half3 rock = lerp(_Cliff.rgb, _CliffDeep.rgb, saturate(i.mask.a + (strata - 0.5h) * 0.5h));
                half side = smoothstep(0.72h, 0.5h, i.normalWS.y);
                half3 color = StylizedLight(lerp(ground, rock, side), i.positionWS, normalize(i.normalWS), 0.12h);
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
