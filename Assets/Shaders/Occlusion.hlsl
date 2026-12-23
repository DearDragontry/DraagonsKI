// Ambient occlusion comes from URP (renderer feature, values in World.cs). It has no antialiasing, so every
// ledge one pixel wide would be a broken black line: dark spots thinner than the reach below are filled up again.
#ifndef VILLAGE_OCCLUSION
#define VILLAGE_OCCLUSION

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/AmbientOcclusion.hlsl"

AmbientOcclusionFactor VillageOcclusion(InputData input, SurfaceData surface, bool transparent)
{
    AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(input, surface, transparent);
#if defined(_SCREEN_SPACE_OCCLUSION)
    float2 uv = input.normalizedScreenSpaceUV, reach = 2 * (_ScreenParams.zw - 1);
    half across = min(SampleAmbientOcclusion(uv - float2(reach.x, 0)), SampleAmbientOcclusion(uv + float2(reach.x, 0)));
    half along = min(SampleAmbientOcclusion(uv - float2(0, reach.y)), SampleAmbientOcclusion(uv + float2(0, reach.y)));
    half open = max(ao.indirectAmbientOcclusion, max(across, along));
#ifdef _ALPHATEST_ON
    open = lerp(0.5, 1, open);   // leaves and grass let light through
#else
    open = lerp(0.2, 1, open);   // never black: some light always bounces in
#endif
    ao.indirectAmbientOcclusion = open;
    ao.directAmbientOcclusion = lerp(1, open, _AmbientOcclusionParam.w);
#endif
    return ao;
}
#define CreateAmbientOcclusionFactor VillageOcclusion   // Lighting.hlsl asks this one

#endif
