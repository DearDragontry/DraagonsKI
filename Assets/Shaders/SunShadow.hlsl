#ifndef VILLAGE_SUN_SHADOW
#define VILLAGE_SUN_SHADOW

// Soft shadows of sun and moon (PCSS): first the mean distance to whatever stands in the way, then a filter as wide as the
// half shadow at that distance. All lengths are metres, so every cascade is equally soft.
// URP asks for MainLightShadow in RealtimeLights.hlsl; the define at the end puts SunShadow in its place.
// shortcut: 1 is near in the shadow map as on Direct3D and Vulkan, for OpenGL the depth has to be turned round.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"

float4 _SunShadow;   // samples to search, samples to filter (0: one plain sample), size of the shadow map, set by Options.Apply
float _SunSize;      // metres of half shadow per metre of distance, set by World.Light

static float3 shadowFacet;   // normal of the surface itself, set by LitFragment
static float2 shadowPixel;

#define SUN_REACH 0.4                                              // widest half shadow
static const float2x2 goldenTurn = { -0.73737, -0.67549, 0.67549, -0.73737 };

struct Spotlit   // a point as one cascade sees it
{
    float3 at;                        // in the shadow map, z is 1 near the sun
    float2 perMetre, low, high;       // low and high: the tile of this cascade
    float2 slope;                     // how far the surface rises to the sun one metre beside this point
    float depth, texel;               // depth per metre, metres per texel
};

Spotlit InCascade(float3 p, int cascade, float3 n, float facing)
{
    Spotlit s;
    float4x4 m = _MainLightWorldToShadow[cascade];
    s.perMetre = float2(length(m._m00_m01_m02), length(m._m10_m11_m12));
    s.depth = length(m._m20_m21_m22);
    s.texel = 1 / (_SunShadow.z * s.perMetre.x);
    s.at = mul(m, float4(p, 1)).xyz;
    s.at.z += 0.5 * s.texel * s.depth;
    s.low = float2(cascade & 1, cascade >> 1) * 0.5 + 0.5 / _SunShadow.z;
    s.high = s.low + 0.5 - 1 / _SunShadow.z;
    s.slope = -float2(dot(n, m._m00_m01_m02), dot(n, m._m10_m11_m12)) / s.perMetre / max(facing, 0.12);
    return s;
}

/// Sum of the distances to what stands in the way, and how many were found.
float2 Search(Spotlit s, float2 dir, float share)
{
    float2 found = 0;
    int count = (int)(_SunShadow.x * share);
    for (int i = 0; i < count; i++)
    {
        float r = SUN_REACH * i * i / (count * count);   // dense in the middle: a blade of grass close by hides behind a finger
        float2 o = dir * r;
        float away = (LOAD_TEXTURE2D(_MainLightShadowmapTexture, (int2)(clamp(s.at.xy + o * s.perMetre, s.low, s.high) * _SunShadow.z)).r - s.at.z) / s.depth - dot(o, s.slope);
        if (away > 0 && away * _SunSize + s.texel >= r) found += float2(away, 1);   // only what is far enough to reach here
        dir = mul(goldenTurn, dir);
    }
    return found;
}

float Filter(Spotlit s, float2 dir, float radius, float share)
{
    float light = 0;
    int count = max(1, (int)(_SunShadow.y * share));
    for (int i = 0; i < count; i++)
    {
        float2 o = dir * sqrt((i + 0.5) / count) * max(radius, 1.3 * s.texel);
        light += SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, float3(clamp(s.at.xy + o * s.perMetre, s.low, s.high), s.at.z + dot(o, s.slope) * s.depth));
        dir = mul(goldenTurn, dir);
    }
    return light / count;
}

// Mean over the block of two by two pixels that the graphics card works on together.
float2 BlockMean(float2 v)
{
    float2 side = 0.5 - ((uint2)shadowPixel & 1);
    v += side.x * ddx_fine(v);
    return v + side.y * ddy_fine(v);
}

half SunShadow(float4 shadowCoord, float3 p, half4 shadowMask, half4 probes, bool receive, bool transparent)
{
    float facing = dot(shadowFacet, _MainLightPosition.xyz), pixel = max(length(ddx(p)), length(ddy(p)));
    int cascade = (int)ComputeCascadeIndex(p);
    bool inside = _MAIN_LIGHT_SHADOWS_CASCADE && cascade < 4 && facing > 0;
    Spotlit s = InCascade(p, min(cascade, 3), shadowFacet, facing);

    // the four pixels of a block look in four directions, BlockMean puts them together
    uint2 xy = (uint2)shadowPixel & 1;
    float turn = 6.2832 * InterleavedGradientNoise(floor(shadowPixel * 0.5), 0) + 1.5708 * (xy.x + 2 * xy.y), light = facing > 0 ? 1 : 0;
    float2 dir = float2(cos(turn), sin(turn)), found = 0;
    float share = (cascade < 2 ? 1 : 0.5) * clamp(0.04 / pixel, 0.4, 1);   // half the samples from about 17 m on, fewer still where a pixel is as wide as the half shadow
    bool soft = _SunShadow.y > 0;
    if (inside && soft) found = Search(s, dir, share);
    found = BlockMean(found);

    float radius = soft ? clamp(found.x / max(found.y, 0.01) * _SunSize, 0.7 * pixel, SUN_REACH) : 0;
    if (inside && (found.y > 0.1 || !soft))
    {
        light = Filter(s, dir, radius, share);
        float4 spheres[4] = { _CascadeShadowSplitSpheres0, _CascadeShadowSplitSpheres1, _CascadeShadowSplitSpheres2, _CascadeShadowSplitSpheres3 };
        float next = saturate(length(p - spheres[cascade].xyz) / spheres[cascade].w * 8 - 7);   // fades over the last eighth
        if (next > 0 && cascade < 3) light = lerp(light, Filter(InCascade(p, cascade + 1, shadowFacet, facing), dir, radius, share), next);
        light = lerp(light, 1, GetMainLightShadowFade(p));
    }
    light = lerp(light, BlockMean(light).x, saturate(radius / pixel * 0.25 - 0.5));   // only wide half shadows, a sharp edge keeps every pixel
    return lerp(1, light, _MainLightShadowParams.x);   // the strength of the light: faint under rain clouds
}

#define MainLightShadow SunShadow

// ---------- Hearths ----------
// The light of a hearth stays in its house and leaves only by the door. No shadow maps: the way from the light to the point is
// cut with the outline of the house. URP asks for AdditionalLightShadow in RealtimeLights.hlsl.
float4 _Homes[16], _HomeTurns[16];   // middle x and z, half length (0: a round hut); cosine and sine of the turn. The nearest homes, set by World.Hearths
float _HomeCount;

float3 AtHome(float3 p, float4 home, float2 turn)
{
    p.xz -= home.xy;
    return float3(p.x * turn.x - p.z * turn.y, p.y, p.x * turn.y + p.z * turn.x);
}

half HomeLight(float3 light, float3 p)
{
    for (int i = 0; i < (int)_HomeCount; i++)
    {
        float4 home = _Homes[i];
        float3 l = AtHome(light, home, _HomeTurns[i].xy), q = AtHome(p, home, _HomeTurns[i].xy);
        bool hut = home.z == 0;
        if (hut ? dot(l.xz, l.xz) > 4 : max(abs(l.x) - 3, abs(l.z) - home.z) > 0) continue;
        if (hut)
        {
            float out_ = length(q.xz) - 2.3, side = abs(q.x) / max(q.z, 0.01);   // the door looks to +z
            return max(1 - smoothstep(0, 0.25, out_), (1 - smoothstep(0.24, 0.4, side)) * step(0, q.z));
        }
        float2 beyond = float2(abs(q.x) - 3, abs(q.z) - home.z);
        half inside = 1 - smoothstep(0, 0.12, max(beyond.x, beyond.y));
        if (q.z > -home.z) return inside;
        float x = lerp(l.x, q.x, (-home.z - l.z) / (q.z - l.z));   // where the way crosses the wall with the door, open from 0 to 1.5
        return max(inside, smoothstep(-0.1, 0.15, x) * (1 - smoothstep(1.35, 1.6, x)));
    }
    return 1;
}

half VillageLightShadow(int index, float3 p, half3 dir, half4 shadowMask, half4 probes, bool receive)
{
    return AdditionalLightShadow(index, p, dir, shadowMask, probes, receive) * HomeLight(_AdditionalLightsPosition[index].xyz, p);
}
#define AdditionalLightShadow VillageLightShadow
#endif
