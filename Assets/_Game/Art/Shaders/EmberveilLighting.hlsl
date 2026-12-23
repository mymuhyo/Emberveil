#ifndef EMBERVEIL_LIGHTING_INCLUDED
#define EMBERVEIL_LIGHTING_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// Set once per scene by WorldLook.
half4 _EvShade;      // colour multiplied into shadowed areas
half4 _EvRim;        // rim light colour
half4 _EvHaze;       // colour of distant and low-lying haze, a = strength
float4 _EvHazeRange; // x = start height, y = full height, z = start distance, w = full distance

// Two soft light bands: lit and shaded, with a narrow blend so forms stay readable at small sizes.
half3 StylizedLight(half3 albedo, float3 positionWS, half3 normalWS, half rimStrength)
{
    Light sun = GetMainLight(TransformWorldToShadowCoord(positionWS, false), true, false);
    half facing = dot(normalWS, sun.direction);
    half lit = smoothstep(-0.08h, 0.32h, facing) * sun.shadowAttenuation;
    half3 color = albedo * lerp(_EvShade.rgb, sun.color, lit);

    // A little sky light from above keeps shaded tops from going flat.
    color += albedo * saturate(normalWS.y) * 0.10h;

    half3 viewWS = GetWorldSpaceNormalizeViewDir(positionWS);
    half rim = pow(1.0h - saturate(dot(viewWS, normalWS)), 3.0h) * saturate(normalWS.y * 0.6h + 0.5h);
    color += _EvRim.rgb * rim * rimStrength * (0.35h + 0.65h * lit);
    return color;
}

half3 ApplyHaze(half3 color, float3 positionWS)
{
    half low = saturate((_EvHazeRange.x - positionWS.y) / max(0.01, _EvHazeRange.x - _EvHazeRange.y));
    half far = saturate((distance(positionWS, _WorldSpaceCameraPos) - _EvHazeRange.z) / max(0.01, _EvHazeRange.w - _EvHazeRange.z));
    return lerp(color, _EvHaze.rgb, saturate(max(low, far * 0.6h)) * _EvHaze.a);
}

float EvHash(float2 p)
{
    p = frac(p * float2(123.34, 345.45));
    p += dot(p, p + 34.345);
    return frac(p.x * p.y);
}

float EvNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(EvHash(i), EvHash(i + float2(1, 0)), f.x), lerp(EvHash(i + float2(0, 1)), EvHash(i + float2(1, 1)), f.x), f.y);
}
#endif
