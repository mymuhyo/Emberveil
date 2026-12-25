Shader "Emberveil/Rock"
{
    // Stone, wood and carved props. uv: xy = place in the painting, z = layer, w = how much moss grows on top, or -1 for bronze.
    // Vertex colour: rgb = tint, a = shade between parts.
    Properties
    {
        _Bump("Surface Strength", Range(0,2)) = 1
        _Flash("Flash", Color) = (0,0,0,0)
        _Dissolve("Dissolve", Range(0,1)) = 0
        [Toggle(_CLEARS)] _Clears("Clears For Heroes Behind It", Float) = 0
        [Toggle(_BREAKS)] _Breaks("Cracks And Falls Apart", Float) = 0
        _Crack("Cracks", Range(0,1)) = 0
        _Fall("Seconds Since It Fell", Float) = 0
        _Chip("Seconds Since The First Stones Broke Off", Float) = 0
        [HDR] _CrackGlow("Light In The Cracks", Color) = (0.4,1.2,2,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "EmberveilWorld.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Flash, _CrackGlow;
            half _Bump, _Dissolve, _Clears, _Breaks, _Crack;
            float _Fall, _Chip;
        CBUFFER_END

        #if defined(_BREAKS)
        // Every stone of a building knows its own middle (piece.xyz) and a number of its own (piece.w, or -1 for the filling inside).
        // From these alone it finds its place at any moment of the collapse, so nothing has to be moved by hand.
        void Tumble(inout float3 at, inout float3 normal, float4 piece)
        {
            float own = piece.w, since = _Fall;
            if (own < 0.0) { at.y -= 6.0 * _Fall * _Fall; return; }
            if (own > 0.93 && piece.y > 1.4) since = max(since, _Chip);
            if (since <= 0.0) return;
            float two = frac(own * 7.13), three = frac(own * 13.71), high = saturate(piece.y / 4.6);
            float time = max(0.0, since - (1.0 - high) * 0.34 - two * 0.16);
            float2 away = normalize(piece.xz + float2(two - 0.5, three - 0.5) * 0.7);
            float3 speed = float3(away * (two > 0.58 ? -0.9 : 0.5 + 2.1 * own) * (0.30 + 1.0 * high), 0.4 + 1.9 * three * high).xzy;
            float rest = 0.10 + 0.55 * two * (1.0 - 0.6 * own), land = (speed.y + sqrt(speed.y * speed.y + 30.0 * max(0.0, piece.y - rest))) / 15.0;
            float flight = min(time, land);
            float turn = (own * 2.0 - 1.0) * 6.0 * flight, s, c;
            sincos(turn, s, c);
            float3 axis = normalize(float3(two - 0.5, 0.25, three - 0.5)), from = at - piece.xyz;
            at = piece.xyz + from * c + cross(axis, from) * s + axis * dot(axis, from) * (1.0 - c) + speed * flight - float3(0, 7.5 * flight * flight, 0);
            normal = normal * c + cross(axis, normal) * s + axis * dot(axis, normal) * (1.0 - c);
            // After a while most of the rubble sinks into the ground. A few stones stay as the mark of what stood here.
            float sink = smoothstep(4.5, 8.5, since - own * 1.5);
            at.y -= sink * (three > 0.80 ? 0.10 + rest * 0.7 : 1.6);
        }

        // Distance to the nearest border between random cells: the lines along which stone breaks.
        float Break(float2 p)
        {
            float2 cell = floor(p), f = p - cell;
            float a = 8.0, b = 8.0;
            [unroll] for (int y = -1; y <= 1; y++) [unroll] for (int x = -1; x <= 1; x++)
            {
                float2 o = float2(x, y), d = o + float2(EvHash(cell + o + 3.7), EvHash(cell + o + 21.3)) - f;
                float q = dot(d, d);
                if (q < a) { b = a; a = q; } else if (q < b) b = q;
            }
            return sqrt(b) - sqrt(a);
        }
        #endif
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
            #pragma shader_feature_local _ _CLEARS _BREAKS
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 uv : TEXCOORD0; float4 piece : TEXCOORD1; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half3 normalWS : TEXCOORD2; half4 color : TEXCOORD3; half clear : TEXCOORD4; float3 stood : TEXCOORD5; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.stood = v.positionOS.xyz;
                #if defined(_BREAKS)
                Tumble(v.positionOS.xyz, v.normalOS, v.piece);
                #endif
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.color = v.color;
                o.color.a *= OpenSky(o.positionWS);
                o.clear = 0;
                #if defined(_CLEARS)
                o.clear = CoversHero(o.positionWS, 1.0);
                #endif
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                if (_Dissolve > 0.0h) clip(EvNoise(i.positionWS.xz * 4.0 + i.positionWS.y * 3.0) - _Dissolve * 1.02h);
                #if defined(_CLEARS)
                ClipClear(i.clear, i.positionCS.xy);
                #endif
                half3 normal = normalize(i.normalWS);
                float layer = floor(i.uv.z + 0.5);
                // A layer number with a quarter added means carved stone: the painting only gives it a soft mottled tone.
                bool carved = i.uv.z - layer > 0.1;
                half4 c = SAMPLE_TEXTURE2D_ARRAY_BIAS(_EvLayers, sampler_EvLayers, i.uv.xy, layer, carved ? 3.6 : 0.0);
                half4 b = SAMPLE_TEXTURE2D_ARRAY_BIAS(_EvBumps, sampler_EvBumps, i.uv.xy, layer, carved ? 3.6 : 0.0);
                if (carved) { half grain = EvNoise(i.positionWS.xz * 9.0 + i.positionWS.y * 7.0); c.rgb *= 0.90h + 0.20h * grain; b.b = 1.0h; b.a = 0.22h; }
                bool metal = i.uv.w < -0.5h;
                half3 bent = BendNormal(normal, i.positionWS, i.uv.xy, b.rg, metal ? 0.0h : _Bump);
                half3 color = metal ? i.color.rgb : c.rgb * i.color.rgb;
                half shine = metal ? 0.85h : b.a, cavity = metal ? 1.0h : b.b;

                // Moss settles where the stone looks up and in its joints.
                float2 grassUv = i.positionWS.xz / 5.0, gx = ddx(grassUv), gy = ddy(grassUv);
                UNITY_BRANCH if (normal.y * 0.72h + bent.y * 0.28h + i.uv.w * 0.95h > 0.55h && i.uv.w > 0.01h)
                {
                    half spread = EvNoise(i.positionWS.xz * 0.85 + 7.0) * 0.62h + EvNoise(i.positionWS.xz * 2.9) * 0.38h;
                    half moss = saturate((normal.y * 0.72h + bent.y * 0.28h - 1.72h + i.uv.w * 0.95h + spread * 0.95h + (0.5h - c.a) * 0.5h) * 4.0h);
                    half4 g = SAMPLE_TEXTURE2D_ARRAY_GRAD(_EvLayers, sampler_EvLayers, grassUv, LAYER_GRASS, gx, gy);
                    color = lerp(color, lerp(dot(g.rgb, half3(0.3h, 0.6h, 0.1h)).xxx, g.rgb, 0.8h) * half3(1.05h, 1.0h, 0.85h), moss);
                    shine *= 1.0h - moss;
                }

                half3 leak = 0;
                #if defined(_BREAKS)
                UNITY_BRANCH if (_Crack > 0.0h && !metal)
                {
                    // Cracks run over the whole building, from joint to joint, and the light of the crystal leaks out of them.
                    float2 at = float2(atan2(i.stood.z, i.stood.x) * 1.5, i.stood.y * 1.15) + (abs(normal.y) > 0.75h ? i.stood.xz * 1.3 : 0.0);
                    at += (float2(EvNoise(at * 3.1), EvNoise(at * 3.1 + 7.7)) - 0.5) * 0.45;
                    half reach = smoothstep(1.02h - 0.72h * _Crack, 1.22h - 0.72h * _Crack, EvNoise(at * 0.8 + 4.0) * 0.6h + 0.4h);
                    half wide = (0.05h + 0.05h * _Crack) * reach + 0.001h, edge = Break(at * 0.95);
                    half gap = reach * (1.0h - smoothstep(wide * 0.55h, wide, edge)), glow = reach * (1.0h - smoothstep(0.0h, wide * 3.0h, edge));
                    // Broken edges are dark, and only the depth of a crack shines.
                    color *= 1.0h - 0.80h * glow;
                    shine *= 1.0h - gap;
                    half deep = reach * (1.0h - smoothstep(wide * 0.12h, wide * 0.5h, edge));
                    leak = _CrackGlow.rgb * (deep * (0.30h + 0.70h * EvNoise(at * 1.3 + _Time.y * 0.35)) + glow * 0.035h) * saturate(1.0 - _Fall * 0.8);
                }
                #endif

                half3 light = WorldLight(color, i.positionWS, bent, i.color.a * lerp(0.55h, 1.0h, cavity), shine) + leak;
                light += MawLight(color, i.positionWS, bent);
                #if defined(_CLEARS)
                // Carved faces look toward the player and away from the sun. Light from the bright ground in front of them keeps them readable.
                light += color * lerp(_EvShade.rgb, _EvRim.rgb, 0.45h) * (saturate(-bent.z * 0.9h + 0.15h) * saturate(0.9h - bent.y * 0.6h) * i.color.a * 0.55h);
                #endif
                if (metal)
                {
                    // Bronze mirrors a bright horizon with darker sky above it, so flat faces stay deep and the cut edges flash.
                    half3 mirror = reflect(-GetWorldSpaceNormalizeViewDir(i.positionWS), bent);
                    half up = mirror.y + (EvNoise(i.positionWS.xz * 3.0 + i.positionWS.y * 5.0) - 0.5h) * 0.12h;
                    half horizon = smoothstep(-0.15h, 0.42h, up) * (1.0h - 0.86h * smoothstep(0.40h, 0.74h, up));
                    half3 around = lerp(_EvHaze.rgb * 0.10h, half3(2.9h, 2.35h, 1.6h), horizon) * _EvCloudTint.rgb;
                    around += half3(2.2h, 1.9h, 1.4h) * _EvCloudTint.rgb * pow(saturate(dot(mirror, normalize(half3(-0.6h, 0.62h, 0.4h)))), 24.0h);
                    light = light * 0.30h + color * around * (0.35h + 0.65h * i.color.a);
                }
                light = lerp(light, _Flash.rgb, _Flash.a);
                return half4(SeaMist(MawMist(ApplyHaze(light, i.positionWS), i.positionWS), i.positionWS), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _BREAKS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 Vert(float4 positionOS : POSITION, float3 normalOS : NORMAL, float4 piece : TEXCOORD1) : SV_POSITION
            {
                #if defined(_BREAKS)
                Tumble(positionOS.xyz, normalOS, piece);
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(positionOS.xyz), TransformObjectToWorldNormal(normalOS), _LightDirection));
                #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return cs;
            }
            half4 Frag() : SV_Target { return 0; }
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
            #pragma shader_feature_local _BREAKS
            float4 Vert(float4 positionOS : POSITION, float4 piece : TEXCOORD1) : SV_POSITION
            {
                #if defined(_BREAKS)
                float3 normal = float3(0, 1, 0);
                Tumble(positionOS.xyz, normal, piece);
                #endif
                return TransformObjectToHClip(positionOS.xyz);
            }
            half4 Frag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }
    }
}
