// Light that the surroundings throw back, Bounce.cs draws it, the lit shader adds it to the ambient light.
#ifndef VILLAGE_BOUNCE
#define VILLAGE_BOUNCE

TEXTURE2D(_BounceLight);   // rgb, a: metres before the eye
float4 _BounceSize;        // of that picture
float _BounceOn;           // strength, 0 in the mirror of the lake

half3 Bounced(float2 uv, float away)
{
    if (_BounceOn <= 0) return 0;
    float2 at = uv * _BounceSize.xy - 0.5, low = floor(at), t = at - low;
    half3 all = 0; float sum = 0;
    for (int k = 0; k < 4; k++)
    {
        float2 o = float2(k & 1, k >> 1), side = lerp(1 - t, t, o);
        half4 one = LOAD_TEXTURE2D(_BounceLight, clamp(low + o, 0, _BounceSize.xy - 1));
        float w = (side.x * side.y + 1e-3) * (saturate(1.5 - abs(one.a - away) / (0.04 * away + 0.1)) + 1e-4);   // not across an edge
        all += w * one.rgb; sum += w;
    }
    return _BounceOn * all / sum;
}
#endif
