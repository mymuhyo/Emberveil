#ifndef EMBERVEIL_LIGHTING_INCLUDED
#define EMBERVEIL_LIGHTING_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// Set once per scene by WorldLook.
half4 _EvShade;      // colour multiplied into shadowed areas
half4 _EvRim;        // rim light colour
half4 _EvHaze;       // colour of distant and low-lying haze, a = strength
float4 _EvHazeRange; // x = start height, y = full height, z = start distance, w = full distance

// Skill lights: xyz = place, w = 1 / radius squared.
float4 _EvLightPlaces[8];
half4 _EvLightColors[8];
float _EvLightCount;
TEXTURE2D(_EvCloudMap); SAMPLER(sampler_EvCloudMap);

#if defined(_EV_RICH) || defined(_EV_ULTRA)
    #define EV_RICH 1
#endif

// Light from skills. A little of it ignores the surface colour, so blue magic still shows on green grass.
half3 SkillLight(half3 albedo, float3 positionWS, half3 normalWS)
{
    half3 sum = 0;
    int count = (int)_EvLightCount;
    for (int i = 0; i < count; i++)
    {
        float3 to = _EvLightPlaces[i].xyz - positionWS;
        float away = dot(to, to);
        half fade = saturate(1.0 - away * _EvLightPlaces[i].w);
        half facing = saturate(dot(normalWS, to * rsqrt(max(away, 0.01))) * 0.65h + 0.35h);
        sum += _EvLightColors[i].rgb * (fade * fade * facing);
    }
    return sum * (albedo * 0.85h + 0.10h);
}

// Thin clouds pass in front of the sun and dim it here and there.
half CloudShade(float3 positionWS)
{
    float2 p = (positionWS.xz + positionWS.y * float2(0.55, -0.7)) * 0.012 + _Time.y * float2(0.0045, 0.0016);
    return 1.0h - 0.45h * smoothstep(0.56h, 0.80h, SAMPLE_TEXTURE2D(_EvCloudMap, sampler_EvCloudMap, p).r);
}

// A wide, even blur for the sun's shadow.
half WideShadow(float3 positionWS)
{
    #if defined(_MAIN_LIGHT_SHADOWS)
    float4 at = TransformWorldToShadowCoord(positionWS);
    if (at.z <= 0.0 || at.z >= 1.0) return 1.0h;
    half sum = 0;
    [unroll] for (int i = 0; i < 12; i++)
    {
        float r = sqrt((i + 0.5) / 12.0) * 3.6, turn = i * 2.39996;
        sum += SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, float3(at.xy + float2(cos(turn), sin(turn)) * r * _MainLightShadowmapSize.xy, at.z));
    }
    return lerp(sum / 12.0h, 1.0h, GetMainLightShadowFade(positionWS));
    #else
    return 1.0h;
    #endif
}

// Two soft light bands: lit and shaded, with a narrow blend so forms stay readable at small sizes.
half3 StylizedLight(half3 albedo, float3 positionWS, half3 normalWS, half rimStrength)
{
    #if defined(_EV_ULTRA)
    Light sun = GetMainLight();
    sun.shadowAttenuation = WideShadow(positionWS);
    #else
    Light sun = GetMainLight(TransformWorldToShadowCoord(positionWS, false), true, false);
    #endif
    #if defined(EV_RICH)
    sun.shadowAttenuation *= CloudShade(positionWS);
    #endif
    half facing = dot(normalWS, sun.direction);
    half lit = smoothstep(-0.08h, 0.32h, facing) * sun.shadowAttenuation;
    half3 color = albedo * lerp(_EvShade.rgb, sun.color, lit);

    // A little sky light from above keeps shaded tops from going flat.
    color += albedo * saturate(normalWS.y) * 0.10h;

    half3 viewWS = GetWorldSpaceNormalizeViewDir(positionWS);
    half rim = pow(1.0h - saturate(dot(viewWS, normalWS)), 3.0h) * saturate(normalWS.y * 0.6h + 0.5h);
    color += _EvRim.rgb * rim * rimStrength * (0.35h + 0.65h * lit);
    #if defined(EV_RICH)
    color += SkillLight(albedo, positionWS, normalWS);
    #endif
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
