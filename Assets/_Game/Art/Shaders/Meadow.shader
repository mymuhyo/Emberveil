Shader "Emberveil/Meadow"
{
    // Short grass over all open ground, drawn by the Ultra setting only. One small field of blades is repeated over the map:
    // every blade finds its own height, size and colour in the baked pictures, so the grass always follows the map.
    // uv: xy = root inside the field, z = how far up the blade, w = chance.
    Properties
    {
        [NoScaleOffset] _Grass("Where Grass Grows", 2D) = "black" {}
    }
    SubShader
    {
        // After everything solid: the blades write no depth, so they never cover a hero, a skill marker or a ring.
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="AlphaTest+20" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM
            #pragma multi_compile_fragment _ _EV_RICH _EV_ULTRA
            #include "EmberveilWorld.hlsl"
            TEXTURE2D(_Grass); SAMPLER(sampler_Grass);
            struct Varyings { float4 positionCS : SV_POSITION; float3 rootWS : TEXCOORD0; half3 normalWS : TEXCOORD1; half4 color : TEXCOORD2; };

            Varyings Vert(float4 positionOS : POSITION, float4 uv : TEXCOORD0)
            {
                Varyings o = (Varyings)0;
                float3 root = TransformObjectToWorld(float3(uv.x, 0, uv.y));
                half grows = SAMPLE_TEXTURE2D_LOD(_Grass, sampler_Grass, MapUv(root.xz), 0).r;
                half size = saturate((grows - uv.w * 0.6h) * 4.0h) * lerp(0.5h, 1.0h, grows);
                // A blade without a place shrinks to nothing and is never drawn.
                if (size < 0.06h) return o;

                float3 shape = TransformObjectToWorld(positionOS.xyz) - root;
                root.y = GroundAt(root.xz);
                float3 at = EvSway(root + shape * size, float2(uv.z * uv.z * 0.45 * size, 1.7), true);

                // Seen from the match camera, a blade takes the depth of the ground behind it. The place on the screen stays the same.
                float3 eye = _WorldSpaceCameraPos;
                float3 behind = eye + (at - eye) * ((eye.y - root.y - 0.02) / max(eye.y - at.y, 0.5));
                o.positionCS = TransformWorldToHClip(lerp(at, behind, smoothstep(7.0, 14.0, eye.y - root.y)));
                o.rootWS = root;
                o.normalWS = normalize(half3(0, 1, 0) + half3(shape.x, 0, shape.z) * (1.6h * uv.z));

                half4 baked = SAMPLE_TEXTURE2D_LOD(_EvShadeMap, sampler_EvShadeMap, MapUv(root.xz), 0);
                half3 ground = SAMPLE_TEXTURE2D_ARRAY_LOD(_EvLayers, sampler_EvLayers, root.xz / 8.3, LAYER_GRASS, 3.0).rgb;
                ground = GroundMood(lerp(dot(ground, half3(0.3h, 0.6h, 0.1h)).xxx, ground, 0.86h), baked);
                // Dark at the root, sunny at the tip, and brighter where a gust passes.
                half gust = EvNoise(root.xz * 0.11 - _Time.y * float2(0.55, 0.32));
                half tip = uv.z;
                o.color.rgb = ground * lerp(half3(0.34h, 0.42h, 0.46h), half3(2.15h, 1.95h, 1.15h) * (0.70h + 0.55h * frac(uv.w * 7.31)), tip) * (1.0h + 0.9h * tip * (gust - 0.45h));
                o.color.a = baked.r * lerp(0.55h, 1.0h, tip);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 color = WorldLight(i.color.rgb, i.rootWS, normalize(i.normalWS), i.color.a, 0.0h);
                return half4(ApplyHaze(color, i.rootWS), 1);
            }
            ENDHLSL
        }
    }
}
