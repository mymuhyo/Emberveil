#ifndef EMBERVEIL_LIGHTING_INCLUDED
#define EMBERVEIL_LIGHTING_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// Set once per scene by WorldLook.
half4 _EvShade;      // colour multiplied into shadowed areas
half4 _EvRim;        // rim light colour
half4 _EvCloudTint;  // day or night over the clouds
half4 _EvHaze;       // colour of distant and low-lying haze, a = strength
float4 _EvHazeRange; // x = start height, y = full height, z = start distance, w = full distance

// Skill lights: xyz = place, w = 1 / radius squared.
float4 _EvLightPlaces[8];
half4 _EvLightColors[8];
float _EvLightCount;
TEXTURE2D(_EvCloudMap); SAMPLER(sampler_EvCloudMap);
float4 _EvTide;      // the change between day and night on its way: x = where its front stands, y = +1 or -1 for the way it runs, z = 1 while it runs
half4 _EvTideBehind, _EvTideAhead, _EvTideGlow;   // what lies behind and ahead of the front is tinted by, and the light of the front
TEXTURE2D(_EvFogMap); SAMPLER(sampler_EvFogMap);  // a = how unseen a place is, set by FogView
half _EvFog;         // 1 while the player's team has fog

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
    [unroll] for (int i = 0; i < 16; i++)
    {
        float r = sqrt((i + 0.5) / 16.0) * 5.0, turn = i * 2.39996;
        sum += SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, float3(at.xy + float2(cos(turn), sin(turn)) * r * _MainLightShadowmapSize.xy, at.z));
    }
    return lerp(sum / 16.0h, 1.0h, GetMainLightShadowFade(positionWS));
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

// Light for detailed characters. mask: r = metal, g = soft shade, a = smoothness.
half3 HeroLight(half3 albedo, half4 mask, float3 positionWS, half3 normalWS, half rimStrength, half shine)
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
    half metal = mask.r, shade = mask.g, rough = max(0.16h, 1.0h - mask.a);
    half3 viewWS = GetWorldSpaceNormalizeViewDir(positionWS);
    half facing = dot(normalWS, sun.direction);
    half lit = smoothstep(-0.15h, 0.75h, facing) * sun.shadowAttenuation;
    half3 diffuse = albedo * (1.0h - 0.62h * metal), gloss = lerp(half3(0.04h, 0.04h, 0.04h), albedo, metal);
    half3 color = diffuse * lerp(_EvShade.rgb * shade, sun.color * (0.55h + 0.45h * shade), lit);
    color += diffuse * saturate(normalWS.y) * 0.14h * shade;

    // The sun's highlight.
    half3 halfway = normalize(sun.direction + viewWS);
    half nh = saturate(dot(normalWS, halfway)), a2 = rough * rough * rough * rough, d = nh * nh * (a2 - 1.0h) + 1.0h;
    half spark = a2 / max(1e-3h, d * d * 4.0h * (0.25h + rough * 0.75h));
    color += gloss * sun.color * (min(spark, 6.0h) * saturate(facing * 1.4h + 0.1h) * sun.shadowAttenuation * shine);

    // What metal mirrors: bright warm sky above, violet clouds below. Cheaper than a real reflection and always on palette.
    half up = reflect(-viewWS, normalWS).y;
    half3 around = lerp(_EvHaze.rgb * 0.34h, half3(1.02h, 0.95h, 0.86h), smoothstep(-0.55h + rough * 0.2h, 0.85h, up));
    half edge = pow(1.0h - saturate(dot(viewWS, normalWS)), 4.0h);
    color += around * (gloss + edge * 0.25h * mask.a) * (shade * shine * (0.45h + 0.55h * lit));

    half rim = pow(1.0h - saturate(dot(viewWS, normalWS)), 3.0h) * saturate(normalWS.y * 0.6h + 0.5h);
    color += _EvRim.rgb * rim * rimStrength * shade * (0.35h + 0.65h * lit);
    #if defined(EV_RICH)
    color += SkillLight(albedo, positionWS, normalWS);
    #endif
    return color;
}

// The light of day and night changes everywhere at once. This corrects it, so the change runs across the map as a wave with a bright front.
half3 TideWave(half3 color, float2 xz)
{
    UNITY_BRANCH if (_EvTide.z < 0.5) return color;
    float bend = (SAMPLE_TEXTURE2D_LOD(_EvCloudMap, sampler_EvCloudMap, xz * 0.013, 0).r - 0.5) * 16.0;
    float past = (_EvTide.x - xz.x) * _EvTide.y + bend;
    half front = exp2(-past * past * 0.10) + 0.35h * saturate(1.0 - past * 0.09) * step(0.0, past);
    return color * lerp(_EvTideAhead.rgb, _EvTideBehind.rgb, smoothstep(-3.0, 3.0, past)) + _EvTideGlow.rgb * front * (color * 1.6h + 0.05h);
}

// Ground the player's team cannot see: less colour, a violet dusk over it, and a soft edge that drifts like mist. Never black.
half3 Dusk(half3 color, float3 positionWS)
{
    UNITY_BRANCH if (_EvFog < 0.5h) return color;
    float2 wisp = SAMPLE_TEXTURE2D_LOD(_EvCloudMap, sampler_EvCloudMap, positionWS.xz * 0.028 + _Time.y * float2(0.010, -0.006), 0).rg - 0.5;
    half unseen = SAMPLE_TEXTURE2D_LOD(_EvFogMap, sampler_EvFogMap, (positionWS.xz + wisp * 5.0) * float2(0.5 / 88.0, 0.5 / 56.0) + 0.5, 0).a;
    unseen = unseen * unseen * (3.0h - 2.0h * unseen);
    half3 dusk = lerp(color, dot(color, half3(0.30h, 0.59h, 0.11h)).xxx, 0.42h) * half3(0.46h, 0.45h, 0.66h) + _EvHaze.rgb * (0.018h + 0.05h * saturate(wisp.x + 0.3));
    return lerp(color, dusk, unseen);
}

half3 ClearHaze(half3 color, float3 positionWS)
{
    half low = saturate((_EvHazeRange.x - positionWS.y) / max(0.01, _EvHazeRange.x - _EvHazeRange.y));
    half far = saturate((distance(positionWS, _WorldSpaceCameraPos) - _EvHazeRange.z) / max(0.01, _EvHazeRange.w - _EvHazeRange.z));
    return TideWave(lerp(color, _EvHaze.rgb, saturate(max(low, far * 0.6h)) * _EvHaze.a), positionWS.xz);
}

half3 ApplyHaze(half3 color, float3 positionWS) { return Dusk(ClearHaze(color, positionWS), positionWS); }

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
