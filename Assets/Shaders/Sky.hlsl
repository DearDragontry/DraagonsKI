#ifndef VILLAGE_SKY_INCLUDED
#define VILLAGE_SKY_INCLUDED

// The colour of the sky in a direction, for the sky itself and for the lake. All values are set by World.Light.
half4 _SkyTop;    // straight up; at the horizon the sky has the colour of the fog
half4 _SkyGlow;   // added above the place where the sun goes up and down
float4 _SunAt;    // direction to the sun, w: 1 when it can be seen
float4 _MoonAt;
float4 _Weather;   // how hard it rains, how wet everything is, how much of a rainbow there is. Set by Rain.cs

half3 SkyColor(float3 ray)
{
    float up = saturate(ray.y);
    half3 color = lerp(unity_FogColor.rgb, _SkyTop.rgb, 1 - exp(-3.2 * up));
    float beside = dot(normalize(ray.xz + 1e-4), normalize(_SunAt.xz + 1e-4)) * 0.5 + 0.5;
    return color + _SkyGlow.rgb * saturate(1 + 12 * ray.y) * (   // below the horizon the plain colour of the fog, or the far end of the lake would show
        beside * beside * beside * exp(-6 * up) + 0.6 * pow(saturate(dot(ray, _SunAt.xyz)), 24));
}

// The picture of the whole sky with the clouds: a square, zenith in the middle, horizon at the rim. See Clouds.cs.
float2 CloudPlace(float3 ray)
{
    float2 p = ray.xz / (abs(ray.x) + abs(ray.z) + max(ray.y, 0));
    return float2(p.x + p.y, p.x - p.y) * 0.5 + 0.5;
}

float3 CloudRay(float2 uv)
{
    float2 p = float2(uv.x + uv.y - 1, uv.x - uv.y);
    return normalize(float3(p.x, 1 - abs(p.x) - abs(p.y), p.y));
}
#endif
