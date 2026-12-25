Shader "Emberveil/Ground"
{
    // The land. Painted layers meet by their own height, so grass grows between stones. A baked map says what lies where.
    // Vertex colour alpha: how far down a cliff the point is.
    Properties
    {
        _BaseX("Distance Of The Bases", Float) = 66
        _Lairs("Boss y, Shrine y, Boss Radius, Shrine Radius", Vector) = (24,-22,6.2,4.5)
        [NoScaleOffset] _Control("Litter, Earth, Cobble, Slab", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "EmberveilWorld.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Lairs;
            float _BaseX;
        CBUFFER_END
        TEXTURE2D(_Control); SAMPLER(sampler_Control);
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM
            #pragma multi_compile_fragment _ _EV_RICH _EV_ULTRA
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; half depth : TEXCOORD2; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.depth = v.color.a;
                return o;
            }

            half3 Tone(half3 c, half strength, half3 tint) { return lerp(dot(c, half3(0.3h, 0.6h, 0.1h)).xxx, c, strength) * tint; }

            struct Surface { half3 color; half2 bump; half cavity, shine, open; };

            // Lays one painted layer under what is already there. The high parts of a layer arrive first, its joints last.
            // Going from the top layer down means a covered pixel stops reading textures early.
            void Lay(inout Surface s, float layer, float2 uv, float lod, half amount, half strength, half3 tint)
            {
                UNITY_BRANCH if (amount > 0.01h && s.open > 0.02h)
                {
                    half4 c = SAMPLE_TEXTURE2D_ARRAY_LOD(_EvLayers, sampler_EvLayers, uv, layer, lod);
                    half over = saturate((amount * 1.3h + c.a - 1.0h) * 4.0h) * s.open;
                    UNITY_BRANCH if (over > 0.004h)
                    {
                        half4 b = SAMPLE_TEXTURE2D_ARRAY_LOD(_EvBumps, sampler_EvBumps, uv, layer, lod);
                        s.color += Tone(c.rgb, strength, tint) * over;
                        s.bump += b.rg * over;
                        s.cavity += b.b * over;
                        s.shine += b.a * over;
                        s.open -= over;
                    }
                }
            }


            // Slabs bend around the centre of a paved round place.
            float2 Around(float2 from, float radius, float tiles, float2 straight)
            {
                float d = length(from);
                return d < radius && d > 2.2 ? float2((atan2(from.y, from.x) * 0.159155 + 0.5) * tiles, d / 9.5 + 0.06) : straight;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 at = i.positionWS;
                float2 p = at.xz;
                half3 normal = normalize(i.normalWS);
                half side = smoothstep(0.74h, 0.52h, normal.y);
                // One detail level for all layers, because sampling inside a branch cannot find it alone.
                float2 dx = ddx(p), dy = ddy(p);
                float lod = 0.5 * log2(max(max(dot(dx, dx), dot(dy, dy)), 1e-9)) + 7.0 - 0.6;

                half4 map = SAMPLE_TEXTURE2D(_Control, sampler_Control, MapUv(p));
                half4 baked = SAMPLE_TEXTURE2D_LOD(_EvShadeMap, sampler_EvShadeMap, MapUv(p), 0);
                half wet = smoothstep(-0.42h, -0.72h, at.y);

                // Round places are paved in rings.
                float2 fromCore = float2(abs(p.x) - _BaseX, p.y), fromBoss = float2(p.x, p.y - _Lairs.x), fromShrine = float2(p.x, p.y - _Lairs.y);
                float2 slabs = p / 9.5;
                UNITY_BRANCH if (map.a > 0.01h) slabs = Around(fromShrine, _Lairs.w + 0.4, 3.0, Around(fromBoss, _Lairs.z + 0.4, 3.0, Around(fromCore, 14.8, 6.0, slabs)));

                Surface s = (Surface)0;
                s.open = 1.0h;
                Lay(s, LAYER_SLAB, slabs, lod, map.a, 0.75h, half3(1.05h, 1.0h, 0.97h));
                Lay(s, LAYER_COBBLE, p / 5.6, lod, map.b, 0.62h, half3(1.0h, 1.0h, 1.0h));
                Lay(s, LAYER_RIVERBED, p / 6.5, lod, wet, 0.8h, half3(1.0h, 1.0h, 1.0h));
                Lay(s, LAYER_EARTH, p / 9.0, lod, max(map.g, wet * 0.62h), 0.58h, half3(1.06h, 1.12h, 1.02h));
                Lay(s, LAYER_LITTER, p.yx / 7.1, lod, map.r, 0.72h, half3(1.0h, 0.98h, 0.92h));
                Lay(s, LAYER_GRASS, p / 8.3, lod, 2.0h, 0.86h, half3(0.98h, 1.0h, 0.98h));

                s.color = GroundMood(s.color, baked);
                s.color *= 1.0h - 0.38h * max(wet, baked.b);
                s.shine = saturate(s.shine + 0.45h * max(wet, baked.b));
                half2 bump = s.bump * 2.0h - 1.0h;
                half3 bent = normalize(normal + half3(bump.x, 0, bump.y) * 0.62h);

                UNITY_BRANCH if (side > 0.01h)
                {
                    // Cliffs show the painting along whichever way they face.
                    half alongX = smoothstep(0.42h, 0.58h, abs(normal.z) / max(abs(normal.x) + abs(normal.z), 0.01h));
                    float2 wall = float2(alongX > 0.5h ? p.x : p.y, at.y) / 8.5;
                    float2 wx = ddx(at.xy), wy = ddy(at.xy);
                    float wallLod = 0.5 * log2(max(max(dot(ddx(at), ddx(at)), dot(ddy(at), ddy(at))), 1e-9)) + 6.9 - 0.8;
                    half4 rc = SAMPLE_TEXTURE2D_ARRAY_LOD(_EvLayers, sampler_EvLayers, wall, LAYER_CLIFF, wallLod);
                    half4 rb = SAMPLE_TEXTURE2D_ARRAY_LOD(_EvBumps, sampler_EvBumps, wall, LAYER_CLIFF, wallLod);
                    half2 rn = rb.rg * 2.0h - 1.0h;
                    half3 rock = rc.rgb * lerp(1.05h, 0.55h, i.depth);
                    // Turf hangs over the lip in ragged tongues.
                    half turf = saturate((0.16h - i.depth + (rc.a - 0.5h) * 0.10h) * 12.0h);
                    rock = lerp(rock, s.color * 0.92h, turf);
                    s.color = lerp(s.color, rock, side);
                    s.cavity = lerp(s.cavity, rb.b, side);
                    s.shine = lerp(s.shine, 0.12h, side);
                    half3 rockNormal = normalize(normal + (alongX > 0.5h ? half3(rn.x, rn.y, 0) : half3(0, rn.y, rn.x)) * 0.9h);
                    bent = normalize(lerp(bent, rockNormal, side));
                }

                half sky = lerp(baked.r, lerp(0.85h, 0.45h, i.depth), side) * lerp(0.55h, 1.0h, s.cavity);
                half3 color = WorldLight(s.color, at, bent, sky, s.shine);

                // Light through ripples dances on the river bed.
                UNITY_BRANCH if (wet > 0.01h)
                {
                    half net = SAMPLE_TEXTURE2D_LOD(_EvWater, sampler_EvWater, p * 0.13 + _Time.y * float2(0.012, 0.017), 0).a * SAMPLE_TEXTURE2D_LOD(_EvWater, sampler_EvWater, p * 0.17 - _Time.y * float2(0.015, 0.010), 0).a;
                    color += s.color * net * (wet * (1.0h - side) * 4.2h);
                }

                UNITY_BRANCH if (side > 0.01h) color += MawLight(s.color, at, bent) * side;
                color = ApplyHaze(color, at);
                UNITY_BRANCH if (side > 0.01h) color = SeaMist(MawMist(color, at), at);
                return half4(color, 1);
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
