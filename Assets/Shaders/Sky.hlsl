#ifndef VILLAGE_SKY_INCLUDED
#define VILLAGE_SKY_INCLUDED

// The colour of the sky in a direction, for the sky itself and for the lake. All values are set by World.Light.
half4 _SkyTop;    // straight up; at the horizon the sky has the colour of the fog
half4 _SkyGlow;   // added above the place where the sun goes up and down
float4 _SunAt;    // direction to the sun, w: 1 when it can be seen
float4 _MoonAt;

half3 SkyColor(float3 ray)
{
    float up = saturate(ray.y);
    half3 color = lerp(unity_FogColor.rgb, _SkyTop.rgb, 1 - exp(-3.2 * up));
    float beside = dot(normalize(ray.xz + 1e-4), normalize(_SunAt.xz + 1e-4)) * 0.5 + 0.5;
    return color + _SkyGlow.rgb * (beside * beside * beside * exp(-6 * up) + 0.6 * pow(saturate(dot(ray, _SunAt.xyz)), 24));
}
#endif
