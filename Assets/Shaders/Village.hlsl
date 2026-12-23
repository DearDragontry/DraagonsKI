#ifndef VILLAGE_INCLUDED
#define VILLAGE_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceData.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"
#ifdef VILLAGE_FORWARD
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"
#endif

// the same in every pass, or the SRP batcher drops the shader
CBUFFER_START(UnityPerMaterial)
half4 _BaseColor;
float4 _HeightArea;
float4 _Waves;
half _Smoothness;
half _Displace;
CBUFFER_END

TEXTURE2D(_HeightMap);

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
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
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

// ---------- Displacement ----------
float WaveHeight(float2 p)
{
    float t = _Time.y;
    float h = sin(dot(p, float2(0.10, 0.44)) + t * 0.9) * 0.45
            + sin(dot(p, float2(-0.52, 0.58)) + t * 1.2) * 0.33
            + sin(dot(p, float2(0.95, 0.70)) - t * 1.5) * 0.22;
    return h * _Waves.z * smoothstep(0, 1, (_Waves.x - p.y) / _Waves.y);
}

float3 Displaced(float3 p)
{
    p.y += _Displace < 1.5
        ? SAMPLE_TEXTURE2D_LOD(_HeightMap, sampler_LinearClamp, (p.xz - _HeightArea.xy) * _HeightArea.z, 0).r
        : WaveHeight(p.xz);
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

Varyings Common(Attributes v)
{
    Varyings o = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_TRANSFER_INSTANCE_ID(v, o);
    o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
    o.normalWS = TransformObjectToWorldNormal(v.normalOS);
    Displace(v, o.positionWS, o.normalWS);
    return o;
}

// ---------- Depth ----------
Varyings DepthVertex(Attributes v)
{
    Varyings o = Common(v);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    return o;
}

half DepthFragment(Varyings i) : SV_Target { return i.positionCS.z; }

half4 DepthNormalsFragment(Varyings i) : SV_Target { return half4(PackNormalWSToTexture(normalize(i.normalWS)), 0); }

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
Varyings LitVertex(Attributes v)
{
    Varyings o = Common(v);
    o.positionCS = TransformWorldToHClip(o.positionWS);
#if USE_VERTEX_SHADOW_COORD_INTERPOLATOR
    o.shadowCoord = TransformWorldToShadowCoord(o.positionWS);
#endif
#if USE_VERTEX_SH_INTERPOLATOR
    o.vertexSH = SampleProbeSHVertex(o.positionWS, o.normalWS, GetWorldSpaceNormalizeViewDir(o.positionWS));
#endif
    return o;
}

half4 LitFragment(Varyings i) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);

    SurfaceData surface = (SurfaceData)0;
    surface.albedo = _BaseColor.rgb;
    surface.smoothness = _Smoothness;
    surface.normalTS = half3(0, 0, 1);
    surface.occlusion = 1;
    surface.alpha = 1;

    InputData input = (InputData)0;
    input.positionWS = i.positionWS;
    input.normalWS = normalize(i.normalWS);
    input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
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

    // flags: specular setup, highlights, premultiply, clear coat, receive shadows, transparent, reflections
    half4 color = UniversalFragmentPBR(input, surface, false, true, false, false, true, false, true);
    return half4(BlendDistanceFog(color.rgb, i.positionCS), 1);
}
#endif

#endif
