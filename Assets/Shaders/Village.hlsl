#ifndef VILLAGE_INCLUDED
#define VILLAGE_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceData.hlsl"
#ifdef VILLAGE_FORWARD
#include "SunShadow.hlsl"
#include "Occlusion.hlsl"
#endif
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"
#ifdef VILLAGE_FORWARD
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"
#include "Patterns.hlsl"
#include "Bounce.hlsl"
#endif

// the same in every pass, or the SRP batcher drops the shader
CBUFFER_START(UnityPerMaterial)
half4 _BaseColor;
float4 _HeightArea;
half _Smoothness;
half _Displace;
half _Sway;
half _Pattern;
half _PatternStrength;
half4 _WornColor;
CBUFFER_END

TEXTURE2D(_HeightMap);
TEXTURE2D(_WornMap);
TEXTURE2D(_MaskMap);
TEXTURE2D(_Cleared);   // the worn map for the grass, alpha 0 where none grows. Set by World.Worn
float4 _ClearedArea;
TEXTURE2D(_Shade);     // red: 1 under the crowns, 0 on the open meadow, green: 1 at the foot of walls and stones, same area. Set by World.Shade
half4 _Litter;         // what lies there: needles and old leaves
SAMPLER(sampler_MaskMap);

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float2 uv : TEXCOORD0;   // cut-out cards: v is 0 at the root and 1 at the free end. Other models: the grain, see Grained
    float2 toB : TEXCOORD1;   // xz from this corner to the two others of its triangle, only on displaced meshes
    float2 toC : TEXCOORD2;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
#if USE_VERTEX_SHADOW_COORD_INTERPOLATOR
    float4 shadowCoord : TEXCOORD2;
#endif
#if USE_VERTEX_SH_INTERPOLATOR
    half3 vertexSH : TEXCOORD3;
#endif
#ifdef _ALPHATEST_ON
    float2 uv : TEXCOORD4;
#endif
#ifdef VILLAGE_FORWARD
    float3 place : TEXCOORD5;   // on the part, in metres
    float3 facet : TEXCOORD6;
    nointerpolation float4 dye : TEXCOORD8;   // of villagers, see Albedo
    float4 grain : TEXCOORD7;   // long direction, or on cut ends the place around the middle and w = 1
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

// ---------- Displacement ----------
float3 Displaced(float3 p)
{
    p.y += SAMPLE_TEXTURE2D_LOD(_HeightMap, sampler_LinearClamp, (p.xz - _HeightArea.xy) * _HeightArea.z, 0).r;
    return p;
}

// Moves the corner and gives it the normal of its displaced triangle, so the facets stay flat.
void Displace(Attributes v, inout float3 p, inout float3 n)
{
    if (_Displace < 0.5) return;
    float3 b = p + float3(v.toB.x, -dot(n.xz, v.toB) / n.y, v.toB.y);
    float3 c = p + float3(v.toC.x, -dot(n.xz, v.toC) / n.y, v.toC.y);
    p = Displaced(p);
    n = normalize(cross(Displaced(b) - p, Displaced(c) - p));
    n *= n.y < 0 ? -1 : 1;
}

// Wind: the free end of a card swings, its root stays where it grows.
float3 Swayed(float3 p, float free)
{
    float gust = sin(dot(p, float3(0.35, 0.2, 0.28)) + _Time.y * 1.3) + 0.5 * sin(dot(p, float3(1.1, 1.7, -0.9)) + _Time.y * 2.9);
    const float2 wind = float2(0.8, 0.6);
    if (_Displace > 0.1)   // grass, ferns and flowers: the stalk bends towards its tip, and squalls run over the meadow
    {
        free *= free;
        float squall = saturate(sin(dot(p.xz, wind) * 0.09 - _Time.y * 0.75 + 1.6 * sin(dot(p.xz, float2(-0.6, 0.8)) * 0.06)));
        squall *= squall * squall;
        p.xz += wind * (gust * (0.8 + squall) + 2.4 * squall) * _Sway * free;
        p.y -= 0.5 * squall * _Sway * free;
        return p;
    }
    p.xz += wind * gust * _Sway * free;
    return p;
}

// ---------- Cut-out ----------
// Drops what lies outside the shape. With MSAA the edge becomes a share of the samples, so it stays smooth.
half Cut(Varyings i)
{
#ifdef _ALPHATEST_ON
    return OutputAlpha(AlphaClip(SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, i.uv).r, 0.5), false);   // 1 without MSAA, else the card would be dithered
#else
    return 1;
#endif
}

Varyings Common(Attributes v)
{
    Varyings o = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_TRANSFER_INSTANCE_ID(v, o);
    o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
    o.normalWS = TransformObjectToWorldNormal(v.normalOS);
    Displace(v, o.positionWS, o.normalWS);
#ifdef _ALPHATEST_ON
    o.uv = v.uv;
    o.positionWS = Swayed(o.positionWS, v.uv.y);
    // tufts of grass sink into the ground where something is built
    if (_Displace > 0.1 && SAMPLE_TEXTURE2D_LOD(_Cleared, sampler_LinearClamp, (o.positionWS.xz - _ClearedArea.xy) * _ClearedArea.z, 0).a < 0.5) o.positionWS.y -= 1.5;
#endif
    return o;
}

// ---------- Depth ----------
Varyings DepthVertex(Attributes v)
{
    Varyings o = Common(v);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    return o;
}

half DepthFragment(Varyings i) : SV_Target
{
    Cut(i);
    return i.positionCS.z;
}

half4 DepthNormalsFragment(Varyings i) : SV_Target
{
    Cut(i);
    float3 n = normalize(i.normalWS);
    n *= dot(n, GetWorldSpaceNormalizeViewDir(i.positionWS)) < 0 ? -1 : 1;   // cards are seen from both sides
    return half4(PackNormalWSToTexture(n), 0);
}

#ifdef VILLAGE_SHADOW
float3 _LightDirection, _LightPosition;   // set by ShadowUtils.SetupShadowCasterConstantBuffer

Varyings ShadowVertex(Attributes v)
{
    Varyings o = Common(v);
#if _CASTING_PUNCTUAL_LIGHT_SHADOW
    float3 toLight = normalize(_LightPosition - o.positionWS);
#else
    float3 toLight = _LightDirection;
#endif
    o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.positionWS, o.normalWS, toLight)));
    return o;
}
#endif

// ---------- Forward ----------
#ifdef VILLAGE_FORWARD
// The models carry the long direction of every part in their uv: x and z of a vector whose parts add up to 1. Around 10 it is a cut end instead.
void Grained(Attributes v, inout Varyings o)
{
    float4x4 m = GetObjectToWorldMatrix();
    float3 size = float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22));
    o.place = v.positionOS.xyz * size;
    o.facet = v.normalOS / size;
    o.dye = float4(v.toB, v.toC);
#ifndef _ALPHATEST_ON
    float2 uv = v.uv;
    if (uv.x > 5) o.grain = float4((uv - 10) * dot(size, 1 - abs(v.normalOS)) * 0.5, 0, 1);
    else o.grain = float4(normalize(float3(uv.x, 1 - abs(uv.x) - abs(uv.y), uv.y) * size), 0);
#endif
}

Varyings LitVertex(Attributes v)
{
    Varyings o = Common(v);
    Grained(v, o);
    o.positionCS = TransformWorldToHClip(o.positionWS);
#if USE_VERTEX_SHADOW_COORD_INTERPOLATOR
    o.shadowCoord = TransformWorldToShadowCoord(o.positionWS);
#endif
#if USE_VERTEX_SH_INTERPOLATOR
    o.vertexSH = SampleProbeSHVertex(o.positionWS, o.normalWS, GetWorldSpaceNormalizeViewDir(o.positionWS));
#endif
    return o;
}

float4 _Weather;   // how hard it rains, how wet everything is, how much of a rainbow there is. Set by Rain.cs
static half puddle = 0;   // 1 where rain stands on bare earth

static const half3 footShade = half3(0.66, 0.68, 0.72);

half3 Albedo(Varyings i)
{
    half3 color = _BaseColor.rgb;
    int kind = (int)(_Pattern + 0.5);
    half strength = _PatternStrength;
    if (kind == 99)   // villagers: one material, the corners know colour and pattern, see Art.Person
    {
        kind = (int)i.dye.x; strength = 2 * frac(i.dye.x);
        color = i.dye.yzw;
    }
    float3 dx = ddx(i.place), dy = ddy(i.place);
    if (kind == 0 || _PatternDetail < 0) return color;

#ifdef _ALPHATEST_ON
    if (_Displace > 0.1)   // tufts and ferns
    {
        half2 under = SAMPLE_TEXTURE2D_LOD(_Shade, sampler_LinearClamp, (i.positionWS.xz - _ClearedArea.xy) * _ClearedArea.z, 0).rg;
        color *= lerp(1, half3(0.5, 0.6, 0.55), under.r) * lerp(1, footShade, under.g) * lerp(0.6, 1, saturate(1.6 * i.uv.y));   // little light reaches the foot of a tuft
    }
#endif

    Spot s = (Spot)0;
    s.size = max(length(dx), length(dy));
    if (kind == PATTERN_GRASS)
    {
        s.p = i.positionWS;
        float2 p = i.positionWS.xz;
        float large = Steps(0.65 * Noise(p * 0.16, 1) + 0.35 * Noise(p * 0.5, 2), 4, s.size), small = Fade(s, 2) * Steps(Noise(p * 1.9, 3), 3, s.size * 2);
        color *= 1 + strength * (large + 0.45 * small + 0.35 * Layer(s, float3(p.x, 0, p.y) * 14, 14, 2, 4)) * half3(1.25, 1, 0.7);
        half2 shades = SAMPLE_TEXTURE2D_LOD(_Shade, sampler_LinearClamp, (p - _ClearedArea.xy) * _ClearedArea.z, 0).rg; half shade = shades.r;
        if (shade > 0 && _HeightArea.z > 0)   // the ground, not the moss on a log
        {
            float under = shade + 0.5 * (Noise(p * 0.7, 8) - 0.5) + 0.3 * Fade(s, 4) * (Noise(p * 3.7, 9) - 0.5);
            half3 litter = _Litter.rgb * (1 + strength * (0.7 * small + 1.4 * Layer(s, float3(p.x, 0, p.y) * 11, 11, 4, 10)));
            color = lerp(color * lerp(1, half3(0.55, 0.68, 0.6), smoothstep(0, 0.6, shade)), litter, 0.6 * Above(under, 0.32, s.size) + 0.3 * Above(under, 0.62, s.size));
        }
        half3 worn = SAMPLE_TEXTURE2D_LOD(_WornMap, sampler_LinearClamp, (p - _HeightArea.xy) * _HeightArea.z, 0).rgb;
        float bare = max(worn.r, worn.g * _WornColor.a);
        if (bare + worn.b > 0)
        {
            float edge = bare + 0.5 * (Noise(p * 1.3, 5) - 0.5) + 0.3 * Fade(s, 5) * (Noise(p * 4.7, 6) - 0.5);
            half3 earth = _WornColor.rgb * (1 + strength * (0.6 * small + Layer(s, float3(p.x, 0, p.y) * 9, 9, 3, 7)));
            earth *= lerp(1, half3(1.05, 1.2, 1.3), worn.b);   // swept floors are paler
            color = lerp(color, earth, max(0.35 * Above(edge, 0.34, s.size) + 0.4 * Above(edge, 0.62, s.size), Above(worn.b, 0.5, s.size)));
            if (_Weather.y > 0) puddle = Above(_Weather.y * bare * (1 - worn.b), 0.6, s.size) * Above(Noise(p * 0.9, 12) + 0.12 * Noise(p * 3.1, 13), 0.76, s.size * 0.5);
        }
        if (_HeightArea.z > 0) color *= lerp(1, footShade, shades.g);
        return color;
    }

    s.seed = unity_RendererUserValue;
    s.p = i.place;
    s.n = normalize(i.facet);
    s.end = i.grain.w > 0.5;
    s.ring = i.grain.xy;
    s.axis = s.end ? s.n : normalize(i.grain.xyz + float3(0, 1e-5, 0));
    float tint = ((s.seed & 255) / 255.0 - 0.5) * 0.7;   // neighbours differ a little
    return color * (1 + strength * (PatternOf(s, kind) + tint));
}

float4 _FireBounce;     // light that the ground around the campfire throws back at night, w: 1 / square of its reach. Set by World.Light
float _ShowOcclusion;   // 1 in the test pictures that show nothing else

// Cards bring the normal of their crown or of the ground below, the same for both sides, so a plant is lit as one body.
half4 LitFragment(Varyings i) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    half alpha = Cut(i);

    SurfaceData surface = (SurfaceData)0;
    surface.albedo = Albedo(i);
    surface.smoothness = _Smoothness;
    half wet = _Weather.y * saturate(1.6 * normalize(i.normalWS).y);   // shortcut: floors under a roof get as dark, a mask of the houses would keep them dry
    surface.albedo *= lerp(1, 0.66, wet) * (1 - 0.5 * puddle);
    surface.smoothness = lerp(_Smoothness, 0.5, 0.6 * wet);
    surface.normalTS = half3(0, 0, 1);
    surface.occlusion = 1;
    surface.alpha = 1;

    InputData input = (InputData)0;
    input.positionWS = i.positionWS;
    input.normalWS = normalize(i.normalWS);
    input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
    surface.emission = unity_FogColor.rgb * (puddle * lerp(0.03, 0.55, pow(1 - saturate(input.viewDirectionWS.y), 4)));   // the sky in a puddle
    shadowPixel = i.positionCS.xy;
    shadowFacet = input.normalWS;
#ifdef _ALPHATEST_ON
    shadowFacet = normalize(cross(ddx(i.positionWS), ddy(i.positionWS)));   // the card itself, on the side of the sun
    shadowFacet *= dot(shadowFacet, _MainLightPosition.xyz) < 0 ? -1 : 1;
#endif
#if USE_VERTEX_SHADOW_COORD_INTERPOLATOR
    input.shadowCoord = i.shadowCoord;
#else
    input.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
#endif
    input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
    input.preExposureMultiplier = GetPreExposureMultiplier();

    GIParams gi = (GIParams)0;
#if USE_VERTEX_SH_INTERPOLATOR
    gi.vertexSH = i.vertexSH;
#endif
    gi.positionWS = input.positionWS;
    gi.normalWS = input.normalWS;
    gi.viewDirWS = input.viewDirectionWS;
    gi.positionSS = i.positionCS.xy;
    InitializeBakedGI(gi, input.bakedGI, input.shadowMask);

    float near = 1 / (1 + dot(input.positionWS.xz, input.positionWS.xz) * _FireBounce.w);
    input.bakedGI += _FireBounce.rgb * (near * near * (0.5 - 0.5 * input.normalWS.y));   // nothing on the ground itself

    input.bakedGI += Bounced(input.normalizedScreenSpaceUV, LinearEyeDepth(i.positionCS.z, _ZBufferParams));

    if (_ShowOcclusion > 0) return half4(CreateAmbientOcclusionFactor(input, surface, false).indirectAmbientOcclusion.xxx, alpha);
    // flags: specular setup, highlights, premultiply, clear coat, receive shadows, transparent, reflections
    half4 color = UniversalFragmentPBR(input, surface, false, true, false, false, true, false, true);
    return half4(BlendDistanceFog(color.rgb, i.positionCS), alpha);
}
#endif

#endif
