Shader "Emberveil/Crystal"
{
    // Cut crystal: every facet catches another part of the sky, light gathers inside and the edges glow.
    Properties
    {
        _BaseColor("Colour", Color) = (0.3,0.8,1,1)
        [HDR] _Emission("Glow", Color) = (0.2,0.7,1,1)
        _TeamColor("Team Colour (unused)", Color) = (0,0,0,0)
        _Flash("Flash", Color) = (0,0,0,0)
        _Dissolve("Dissolve", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "EmberveilLighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _Emission, _TeamColor, _Flash;
            half _Dissolve;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; float3 positionOS : TEXCOORD2; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionOS = v.positionOS.xyz;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                if (_Dissolve > 0.0h) clip(EvNoise(i.positionWS.xz * 4.0 + i.positionWS.y * 3.0) - _Dissolve * 1.02h);
                half3 n = normalize(i.normalWS), v = GetWorldSpaceNormalizeViewDir(i.positionWS), r = reflect(-v, n);
                half facing = saturate(dot(n, v));
                // Facets toward the sun turn almost white, the others stay deep, so the cut shows from far away.
                half lit = smoothstep(-0.25h, 0.85h, dot(n, GetMainLight().direction));
                half3 deep = _BaseColor.rgb * _BaseColor.rgb * 0.42h, pale = lerp(_BaseColor.rgb, half3(1, 1, 1), 0.38h) * 1.05h;
                half glint = 0.5h + 0.5h * sin(dot(r, half3(5.1h, 3.3h, 4.2h)));
                half spark = pow(saturate(dot(r, normalize(half3(-0.45h, 0.75h, 0.35h)))), 10.0h);
                // Veins of light deep inside slide as the view moves.
                float3 inside = i.positionOS * 2.3 - TransformWorldToObjectDir(v) * 0.7;
                half vein = smoothstep(0.50h, 0.80h, EvNoise(inside.xy + inside.z * 1.7 + float2(0, _Time.y * 0.15)));
                half3 color = lerp(deep, pale, lit * (0.55h + 0.45h * glint)) + _Emission.rgb * (0.04h + 0.30h * vein + 0.75h * pow(1.0h - facing, 2.2h));
                color += spark * 1.6h;
                color = lerp(color, _Flash.rgb, _Flash.a);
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
