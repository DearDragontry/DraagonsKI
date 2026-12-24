#ifndef VILLAGE_PATTERNS_INCLUDED
#define VILLAGE_PATTERNS_INCLUDED

// Material patterns out of noise and maths. Every pattern is a brightness change around 0, so the average stays the palette colour,
// and every part of it fades out before it gets as small as a pixel, so nothing shimmers in the distance.

// the order of the enum Pattern in Art.cs
#define PATTERN_GRASS 1
#define PATTERN_BARK 2
#define PATTERN_BIRCH 3
#define PATTERN_WOOD 4
#define PATTERN_STRAW 5
#define PATTERN_CLAY 6
#define PATTERN_STONE 7
#define PATTERN_HIDE 8
#define PATTERN_LINEN 9
#define PATTERN_HAIR 10
#define PATTERN_LEAF 11
#define PATTERN_MARBLE 12

float _PatternDetail;   // set by Options.Apply: 0 leaves only the large shapes, 1 leaves out the finest, below 0 none at all

float Hash(int3 c, uint seed)
{
    uint h = (uint)c.x * 73856093u ^ (uint)c.y * 19349663u ^ (uint)c.z * 83492791u ^ seed * 2654435761u;
    h = (h ^ (h >> 13)) * 1274126177u;
    h = (h ^ (h >> 15)) * 2246822519u;
    return (h >> 8) * (1.0 / 16777216.0);
}

/// The triangle of a grid with cells of one unit that a point lies in, for Hash.
int3 Triangle(float2 q)
{
    q += 0.1 * sin(q.yx * 0.9);
    return int3((int2)floor(q), frac(q.x) > frac(q.y));
}

float Noise(float3 p, uint seed)
{
    float3 f = floor(p), t = p - f;
    int3 i = (int3)f;
    t = t * t * (3 - 2 * t);
    float4 a = float4(Hash(i, seed), Hash(i + int3(1, 0, 0), seed), Hash(i + int3(0, 1, 0), seed), Hash(i + int3(1, 1, 0), seed));
    float4 b = float4(Hash(i + int3(0, 0, 1), seed), Hash(i + int3(1, 0, 1), seed), Hash(i + int3(0, 1, 1), seed), Hash(i + int3(1, 1, 1), seed));
    a = lerp(a, b, t.z);
    a.xy = lerp(a.xy, a.zw, t.y);
    return lerp(a.x, a.y, t.x);
}

float Noise(float2 p, uint seed)
{
    float2 f = floor(p), t = p - f;
    int3 i = int3((int2)f, 0);
    t = t * t * (3 - 2 * t);
    return lerp(lerp(Hash(i, seed), Hash(i + int3(1, 0, 0), seed), t.x), lerp(Hash(i + int3(0, 1, 0), seed), Hash(i + int3(1, 1, 0), seed), t.x), t.y);
}

struct Spot
{
    float3 p;       // place on the part in metres
    float3 n;       // its facet
    float3 axis;    // long direction of the part
    float2 ring;    // on a cut end: place around the heart of the wood
    bool end;
    float size;     // metres per pixel
    uint seed;
};

// 1 where details with this many repeats per metre are wide enough on the screen, 0 where they would flicker
float Fade(Spot s, float perMetre)
{
    float finest = _PatternDetail < 0.5 ? 6 : _PatternDetail < 1.5 ? 30 : 1000;
    return perMetre > finest ? 0 : saturate(2 - 4 * s.size * perMetre);
}

// Noise around 0 in a few steps, the edges as soft as a pixel needs
float Steps(float x, float steps, float soft)
{
    x = saturate((x - 0.5) * 1.6 + 0.5) * steps;
    float w = clamp(soft * steps * 2, 0.12, 0.5);
    return (floor(x) + smoothstep(0.5 - w, 0.5 + w, frac(x))) / steps * 2 - 1;
}

float Above(float x, float edge, float soft) { return smoothstep(edge - max(soft, 0.03), edge + max(soft, 0.03), x); }

// Place squeezed along the axis: noise there becomes fibres
float3 Fibre(Spot s, float across, float along) { return s.p * across + s.axis * dot(s.p, s.axis) * (along - across); }

// One layer of stepped noise
float Layer(Spot s, float3 p, float perMetre, float steps, uint seed)
{
    float f = Fade(s, perMetre);
    return f <= 0 ? 0 : f * Steps(Noise(p, s.seed + seed), steps, s.size * perMetre);
}

// The facet laid flat along the axis
float2 Flat(Spot s)
{
    float3 side = cross(s.n, s.axis);
    side = dot(side, side) < 0.01 ? normalize(cross(s.n, abs(s.n.y) < 0.9 ? float3(0, 1, 0) : float3(1, 0, 0))) : normalize(side);
    return float2(dot(s.p, side), dot(s.p, cross(side, s.n)));
}

// Short straws scattered over a surface, one in every few cells
float Straws(Spot s, float2 p, float perMetre, float share)
{
    float f = Fade(s, perMetre * 4);
    if (f <= 0) return 0;
    p *= perMetre;
    int3 c = int3((int2)floor(p), 7);
    float turn = Hash(c, s.seed) * 6.28;
    float2 d = float2(cos(turn), sin(turn)), q = p - floor(p) - 0.5;
    float2 l = float2(abs(dot(q, d)) - 0.32, abs(dot(q, float2(-d.y, d.x))) - 0.045);
    float w = max(s.size * perMetre, 0.02);
    return f * (Hash(c + 3, s.seed) < share) * (1 - smoothstep(-w, w, max(l.x, l.y)));
}

// Cracks between dried plates: near the border of two cells
float Cracks(Spot s, float2 p, float perMetre)
{
    float f = Fade(s, perMetre * 6);
    if (f <= 0) return 0;
    p *= perMetre;
    int2 c = (int2)floor(p);
    float a = 9, b = 9;
    for (int y = -1; y <= 1; y++)
        for (int x = -1; x <= 1; x++)
        {
            int3 k = int3(c + int2(x, y), 11);
            float d = length(float2(k.xy) + float2(Hash(k, s.seed), Hash(k + 5, s.seed)) - p);
            b = min(b, max(a, d));
            a = min(a, d);
        }
    float w = max(s.size * perMetre, 0.025);
    return f * (1 - smoothstep(0.03, 0.03 + 2 * w, b - a)) * Above(Noise(p * 0.7, s.seed + 9), 0.5, 0.1);
}

float Wood(Spot s)
{
    float x;
    if (s.end)
    {
        // growth rings, a little out of round
        float r = length(s.ring) + 0.012 * (Noise(float3(normalize(s.ring + 1e-4) * 1.7, 0), s.seed) - 0.5);
        x = 0.6 * Fade(s, 30) * Steps(0.5 + 0.5 * sin(r * 30 * 6.283), 1, s.size * 30) + 0.3 * Layer(s, s.p * 14, 14, 2, 1);
    }
    else
    {
        float bend = 1.5 * (Noise(Fibre(s, 5, 1.3), s.seed + 2) - 0.5);
        x = 0.5 * Layer(s, Fibre(s, 9, 0.6) + bend, 9, 3, 3)
          + 0.45 * Layer(s, Fibre(s, 34, 1.6) + bend * 2, 34, 2, 4);
    }
    return x;
}

// Brightness change of the surface, about -1 to 1; the caller scales it.
float PatternOf(Spot s, int kind)
{
    float x = 0;
    [branch] switch (kind)
    {
        case PATTERN_BARK:
        {
            if (s.end) { x = Wood(s); break; }
            // furrows: thin dark valleys where the noise crosses its middle
            float f = Fade(s, 30), furrow = 0;
            if (f > 0) furrow = f * (0.42 - 1.5 * (1 - Above(abs(Noise(Fibre(s, 30, 1.7), s.seed) - 0.5), 0.1, s.size * 15)));
            x = furrow + 0.4 * Layer(s, Fibre(s, 9, 0.8), 9, 3, 1) + 0.3 * Layer(s, Fibre(s, 45, 6), 45, 2, 2);
            break;
        }
        case PATTERN_BIRCH:
        {
            // short dark marks around the trunk
            float f = Fade(s, 24), mark = 0;
            if (f > 0) mark = f * (0.32 - 2.6 * Above(Noise(Fibre(s, 5, 24), s.seed), 0.74, s.size * 12));
            x = mark + 0.3 * Layer(s, Fibre(s, 2.5, 5), 5, 3, 1);
            break;
        }
        case PATTERN_WOOD:
            x = Wood(s);
            break;
        case PATTERN_STRAW:
            if (s.end) x = 0.7 * Layer(s, s.p * 45, 45, 2, 1);
            else x = 0.45 * Layer(s, Fibre(s, 11, 0.7), 11, 3, 1) + 0.6 * Layer(s, Fibre(s, 38, 1.8), 38, 2, 2) + 0.35 * Layer(s, Fibre(s, 95, 3), 95, 2, 3);
            break;
        case PATTERN_CLAY:
        {
            float2 p = Flat(s);
            x = 0.55 * Layer(s, s.p * 2.6, 2.6, 3, 1) + 0.3 * Layer(s, s.p * 9, 9, 2, 2)
                 - 1.0 * Cracks(s, p, 3.2) + 1.6 * Straws(s, p, 9, 0.16);
            break;
        }
        case PATTERN_STONE:
        {
            float speck = 0, vein = 0, f = Fade(s, 45);
            if (f > 0) { float grit = Noise(s.p * 45, s.seed + 3); speck = f * (Above(grit, 0.72, s.size * 22) - Above(1 - grit, 0.72, s.size * 22)); }
            f = Fade(s, 12);
            if (f > 0) vein = f * (1 - Above(abs(Noise(s.p * 3.1 + 0.6 * Noise(s.p * 9, s.seed + 6), s.seed + 5) - 0.5), 0.02, s.size * 3));
            x = 0.6 * Layer(s, s.p * 3.5, 3.5, 3, 1) + 0.3 * Layer(s, s.p * 11, 11, 2, 2) + 0.9 * speck + 0.8 * vein;
            break;
        }
        case PATTERN_HIDE:
            x = 0.6 * Layer(s, s.p * 7, 7, 3, 1) + 0.35 * Layer(s, Fibre(s, 60, 18), 60, 2, 2);
            break;
        case PATTERN_LINEN:
        {
            // coarse weave: threads over and under
            float f = Fade(s, 60);
            float2 p = Flat(s) * 60 * 3.1416;
            x = 0.35 * Layer(s, s.p * 6, 6, 3, 1) + (f <= 0 ? 0 : 0.6 * f * sin(p.x) * sin(p.y));
            break;
        }
        case PATTERN_HAIR:
            x = 0.4 * Layer(s, s.p * 8, 8, 3, 1) + 0.5 * Layer(s, Fibre(s, 50, 7), 50, 2, 2);
            break;
        case PATTERN_LEAF:
            x = Layer(s, s.p * 0.9, 0.9, 4, 1);
            break;
        case PATTERN_MARBLE:
        {
            // clouds, and veins where bent noise crosses its middle: a few wide ones, many fine ones
            float3 bent = s.p * 1.7 + 1.1 * Noise(s.p * 3.7, s.seed + 6);
            float f = Fade(s, 8), wide = 0, fine = 0;
            if (f > 0) wide = f * (1 - Above(abs(Noise(bent, s.seed + 5) - 0.5), 0.035, s.size * 2));
            f = Fade(s, 20);
            if (f > 0) fine = f * (1 - Above(abs(Noise(bent * 2.6, s.seed + 8) - 0.5), 0.022, s.size * 5));
            x = 0.6 * Layer(s, s.p * 2.2, 2.2, 3, 1) - 1.5 * wide - 0.7 * fine;
            break;
        }
    }
    return x;
}
#endif
