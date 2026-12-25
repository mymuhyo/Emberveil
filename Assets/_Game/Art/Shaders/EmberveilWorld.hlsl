#ifndef EMBERVEIL_WORLD_INCLUDED
#define EMBERVEIL_WORLD_INCLUDED

#include "EmberveilLighting.hlsl"

// Painted surfaces, in the order of Tools/world3d/pack.py.
#define LAYER_GRASS 0
#define LAYER_LITTER 1
#define LAYER_EARTH 2
#define LAYER_COBBLE 3
#define LAYER_SLAB 4
#define LAYER_RIVERBED 5
#define LAYER_CLIFF 6
#define LAYER_MASONRY 7
#define LAYER_BARK 8

#define WATER_LEVEL -0.68

// Set by WorldLook and GroundHeight.
TEXTURE2D_ARRAY(_EvLayers); SAMPLER(sampler_EvLayers);  // rgb colour, a height
TEXTURE2D_ARRAY(_EvBumps); SAMPLER(sampler_EvBumps);    // rg normal, b cavity, a shine
TEXTURE2D(_EvShadeMap); SAMPLER(sampler_EvShadeMap);    // r open sky, g warm or cool patch, b damp, a under trees
TEXTURE2D(_EvWater); SAMPLER(sampler_EvWater);          // rg ripples, b foam, a light net
TEXTURE2D(_EvHeightMap); SAMPLER(sampler_EvHeightMap);
float4 _EvHeightMapSize;
half4 _EvBounce;       // light thrown back up from the ground
float4 _EvHeroes[10];  // xyz = where heroes stand, w = 1 when the slot is used
float4 _EvMaw;
TEXTURE2D(_EvCloudSea); SAMPLER(sampler_EvCloudSea);         // xy = middle of the Maw, z = how far its cloud has turned. Set by MawView
float _EvNight;        // 0 by day, 1 by night
half4 _EvMawColor;     // the light that shines up out of the chasm

float2 MapUv(float2 xz) { return xz * float2(0.5 / 88.0, 0.5 / 56.0) + 0.5; }

float GroundAt(float2 xz) { return SAMPLE_TEXTURE2D_LOD(_EvHeightMap, sampler_EvHeightMap, (xz + _EvHeightMapSize.xy) * _EvHeightMapSize.zw, 0).r; }

// How much open sky a point near the ground sees, from the baked map. It fades out with height.
half OpenSky(float3 positionWS)
{
    half baked = SAMPLE_TEXTURE2D_LOD(_EvShadeMap, sampler_EvShadeMap, MapUv(positionWS.xz), 0).r;
    return lerp(baked, 1.0h, saturate((positionWS.y - GroundAt(positionWS.xz)) * 0.7h));
}

Light WorldSun(float3 positionWS)
{
    #if defined(_EV_ULTRA)
    Light sun = GetMainLight();
    sun.shadowAttenuation = WideShadow(positionWS);
    #else
    Light sun = GetMainLight(TransformWorldToShadowCoord(positionWS, false), true, false);
    #endif
    #if defined(EV_RICH)
    sun.shadowAttenuation *= CloudShade(positionWS);
    // Under the northern trees the sun arrives in moving patches.
    float2 spot = positionWS.xz + positionWS.y * float2(0.85, -0.45);
    half under = SAMPLE_TEXTURE2D_LOD(_EvShadeMap, sampler_EvShadeMap, MapUv(positionWS.xz), 0).a;
    UNITY_BRANCH if (under > 0.01h)
    {
        half leaves = SAMPLE_TEXTURE2D_LOD(_EvCloudMap, sampler_EvCloudMap, spot * 0.052 + float2(sin(_Time.y * 0.31), cos(_Time.y * 0.23)) * 0.006, 0).r;
        sun.shadowAttenuation *= 1.0h - under * 0.62h * smoothstep(0.42h, 0.56h, leaves);
    }
    #endif
    return sun;
}

// Slow drifts of warmer and cooler ground hide the repetition of the paintings. The woods lie deeper and cooler than
// the open roads, which leads the eye along the lanes.
half3 GroundMood(half3 color, half4 baked)
{
    color *= lerp(half3(0.58h, 0.74h, 0.74h), half3(1.22h, 1.14h, 0.94h), smoothstep(0.26h, 0.72h, baked.g));
    return color * lerp(half3(1, 1, 1), half3(0.66h, 0.76h, 0.78h), baked.a);
}

// One wind for the whole map, plus blades that lean away from heroes walking through.
float3 EvSway(float3 positionWS, float2 bend, bool heroes)
{
    float reach = bend.x * bend.y, t = _Time.y;
    float gust = EvNoise(positionWS.xz * 0.11 - t * float2(0.55, 0.32));
    float2 wind = float2(0.75, -0.35) * (gust * 0.9 - 0.2) + float2(sin(t * 2.3 + positionWS.x * 1.3), cos(t * 1.9 + positionWS.z * 1.1)) * 0.16;
    float2 push = wind * 0.22;
    if (heroes)
    {
        [unroll] for (int i = 0; i < 10; i++)
        {
            float2 away = positionWS.xz - _EvHeroes[i].xz;
            float near = saturate(1.0 - dot(away, away) * 0.7) * _EvHeroes[i].w;
            push += away * rsqrt(dot(away, away) + 0.02) * near * 0.85;
        }
    }
    positionWS.xz += push * reach;
    positionWS.y -= dot(push, push) * reach * 0.35;
    return positionWS;
}

// How much a point stands between the camera and a hero, from 0 to 1. <reach> is the room around the hero that opens up.
float CoversHero(float3 positionWS, float reach)
{
    float clear = 0;
    [unroll] for (int i = 0; i < 10; i++)
    {
        float3 to = _EvHeroes[i].xyz + float3(0, 0.9, 0) - _WorldSpaceCameraPos, from = positionWS - _WorldSpaceCameraPos;
        float along = dot(from, to) / dot(to, to);
        clear = max(clear, smoothstep(reach * 2.0, reach, length(from - to * along)) * step(along, 0.985) * _EvHeroes[i].w);
    }
    return clear;
}

// Thins a surface out in a fine pattern instead of blending, so it needs no sorting.
void ClipClear(half clear, float2 pixel)
{
    if (clear < 0.02h) return;
    static const half4x4 pattern = { 0.03h,0.53h,0.16h,0.66h, 0.78h,0.28h,0.91h,0.41h, 0.22h,0.72h,0.09h,0.59h, 0.97h,0.47h,0.84h,0.34h };
    uint2 cell = (uint2)pixel & 3;
    clip(pattern[cell.y][cell.x] - clear * 0.82h);
}

// Light for stone, earth and plants: warm sun, violet sky from above, warm bounce from below, baked contact shade.
half3 WorldLight(half3 albedo, float3 positionWS, half3 normalWS, half sky, half shine)
{
    Light sun = WorldSun(positionWS);
    half lit = smoothstep(-0.04h, 0.60h, dot(normalWS, sun.direction)) * sun.shadowAttenuation;
    half up = normalWS.y * 0.5h + 0.5h;
    half3 shade = (_EvShade.rgb * (0.55h + 0.75h * up) + _EvBounce.rgb * (1.0h - up)) * sky;
    half3 color = albedo * lerp(shade, sun.color * (0.72h + 0.28h * sky), lit);

    half3 viewWS = GetWorldSpaceNormalizeViewDir(positionWS);
    half3 halfway = normalize(sun.direction + viewWS);
    half gloss = pow(saturate(dot(normalWS, halfway)), 10.0h + 90.0h * shine);
    color += sun.color * (gloss * shine * lit * 0.55h);
    half rim = pow(1.0h - saturate(dot(viewWS, normalWS)), 4.0h) * up;
    color += _EvRim.rgb * (rim * 0.10h * sky);
    #if defined(EV_RICH)
    color += SkillLight(albedo, positionWS, normalWS);
    #endif
    return color;
}

// Light from the clouds of the Maw climbs the walls of the chasm and fades out just below the rim.
half3 MawLight(half3 albedo, float3 positionWS, half3 normalWS)
{
    float2 d = positionWS.xz - _EvMaw.xy;
    half near = saturate((14.0 - length(d)) * 0.5), deep = saturate((-0.35 - positionWS.y) * 0.21);
    half3 glow = _EvMawColor.rgb * (near * deep * (0.5h + 1.6h * deep) * (1.1h - 0.6h * normalWS.y));
    // Upright faces toward the camera never see the sun. The bright cloud in front of them lights them softly, so the columns stay readable.
    half wall = near * saturate((-0.05 - positionWS.y) * 2.0) * saturate(-normalWS.z * 1.3h) * (1.0h - saturate(normalWS.y * 1.4h));
    return albedo * (glow + _EvCloudTint.rgb * half3(0.40h, 0.38h, 0.50h) * wall);
}

// The sea of cloud far below the map, seen at a point of its surface: two layers of painted billows with open violet water between them.
#define SEA_LEVEL -15.0
half3 SeaOfCloud(float2 xz)
{
    float2 drift = _Time.y * 0.0035;
    // The lower layer shifts with the camera, which reads as depth between the two.
    float2 upper = xz * 0.026 + drift, lower = (xz + _WorldSpaceCameraPos.xz * 0.35) * 0.0161 + float2(0.37, 0.11) - drift * float2(0.4, 0.7);
    half2 wide = SAMPLE_TEXTURE2D(_EvCloudMap, sampler_EvCloudMap, xz * 0.0061 + drift * 0.25).rg;
    half4 low = SAMPLE_TEXTURE2D(_EvCloudSea, sampler_EvCloudSea, lower), high = SAMPLE_TEXTURE2D(_EvCloudSea, sampler_EvCloudSea, upper);
    const half3 fold = half3(0.72h, 0.46h, 1.05h), head = half3(1.56h, 1.37h, 1.47h);
    half3 one = high.rgb * high.rgb * lerp(fold, head, high.a * high.a * (3.0h - 2.0h * high.a)), two = low.rgb * low.rgb * lerp(fold, head, low.a * low.a * (3.0h - 2.0h * low.a));
    // Broad banks hide that the painting repeats, and throw a soft shade on what lies deeper.
    half bank = smoothstep(0.10h, 0.55h, wide.r + (high.a - 0.5h) * 0.5h);
    half3 below = lerp(half3(0.17h, 0.12h, 0.32h), two * 0.80h, smoothstep(0.15h, 0.55h, low.a + wide.g * 0.3h));
    below *= 1.0h - 0.32h * smoothstep(0.0h, 0.5h, bank);
    return TideWave(lerp(below, one * (0.90h + 0.20h * wide.g), bank) * _EvCloudTint.rgb, xz);
}

// Rocks under the map sink into that sea. They take on the colour of the cloud right behind them, so nothing ends in a hard line.
half3 SeaMist(half3 color, float3 positionWS)
{
    float2 d = positionWS.xz - _EvMaw.xy;
    UNITY_BRANCH if (positionWS.y > -1.6 || dot(d, d) < 170.0) return color;
    float3 view = positionWS - _WorldSpaceCameraPos;
    float2 behind = positionWS.xz + view.xz / min(view.y, -0.1) * (SEA_LEVEL - positionWS.y);
    float heads = EvNoise(positionWS.xz * 0.55 + _Time.y * 0.06) - 0.5;
    return lerp(color, SeaOfCloud(behind), smoothstep(-1.6, -7.4, positionWS.y - heads * 2.4));
}

// The painted cloud of the Maw drifts around the island. Its light is painted from one side, so it slides instead of turning:
// two copies slide and start again in turns, and each is unseen at the moment it starts again.
half4 MawWhirl(float2 xz, float layer)
{
    float2 d = xz - _EvMaw.xy;
    float reach = max(length(d), 1.0);
    float2 along = float2(-d.y, d.x) / reach * 3.4 - d / reach * 0.5;
    float beat = _EvMaw.z * (1.7 - 0.35 * layer) + layer * 0.37 + EvNoise(xz * 0.12) * 0.18, a = frac(beat), b = frac(beat + 0.5);
    float size = 0.092 + 0.022 * (2.0 - layer);
    float2 start = layer * float2(0.37, 0.61);
    half4 one = SAMPLE_TEXTURE2D_LOD(_EvCloudSea, sampler_EvCloudSea, (xz - along * (a - 0.5)) * size + start, 0);
    half4 two = SAMPLE_TEXTURE2D_LOD(_EvCloudSea, sampler_EvCloudSea, (xz - along * (b - 0.5)) * size + start + 0.43, 0);
    // The higher head covers the lower one while they change over, so the billows stay crisp instead of fading into a blur.
    half turn = abs(a * 2.0 - 1.0);
    half4 c = lerp(one, two, smoothstep(0.38h, 0.62h, turn + (two.a - one.a) * 0.9h * turn * (1.0h - turn) * 2.0h));
    // Violet in the folds, rose-white on the heads, and light from far below between them.
    half high = c.a;
    c.rgb = c.rgb * c.rgb * lerp(half3(0.62h, 0.38h, 1.05h), half3(1.72h, 1.66h, 1.95h), high * high * (3.0h - 2.0h * high)) * _EvCloudTint.rgb;
    c.rgb += _EvMawColor.rgb * (0.03h + 0.09h * (1.0h - high) * (1.0h - high));
    return c;
}

// The walls of the Maw sink into its cloud softly and take on the same whirl, so no layer cuts them in a line.
half3 MawMist(half3 color, float3 positionWS)
{
    float2 d = positionWS.xz - _EvMaw.xy;
    UNITY_BRANCH if (positionWS.y > -1.0 || dot(d, d) > 190.0) return color;
    float3 view = positionWS - _WorldSpaceCameraPos;
    half4 cloud = MawWhirl(positionWS.xz + view.xz / min(view.y, -0.1) * (-5.3 - positionWS.y), 2.0);
    return lerp(color, cloud.rgb * 0.94h, smoothstep(-2.2, -5.2, positionWS.y - (cloud.a - 0.4h) * 2.2));
}

// Turns a stored normal into the world, using how the texture lies on the surface.
half3 BendNormal(half3 normalWS, float3 positionWS, float2 uv, half2 bump, half strength)
{
    float3 dpx = ddx(positionWS), dpy = ddy(positionWS);
    float2 dux = ddx(uv), duy = ddy(uv);
    float3 crossY = cross(dpy, normalWS), crossX = cross(normalWS, dpx);
    float3 t = crossY * dux.x + crossX * duy.x, b = crossY * dux.y + crossX * duy.y;
    float scale = rsqrt(max(max(dot(t, t), dot(b, b)), 1e-12));
    half2 n = (bump * 2.0h - 1.0h) * strength;
    return normalize(normalWS + (half3)(t * scale) * n.x + (half3)(b * scale) * n.y);
}
#endif
