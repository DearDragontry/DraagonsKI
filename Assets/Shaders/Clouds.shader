// Heaps of cloud, calculated through 3D noise into a picture of the whole sky, see Clouds.cs. Sky.shader lays it over the sky. Clouds.mat keeps it in the build.
Shader "Hidden/Villages/Clouds"
{
    HLSLINCLUDE
    #pragma target 4.5
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Patterns.hlsl"
    #include "Sky.hlsl"

    struct Varyings
    {
        float4 positionCS : SV_POSITION;
        float2 uv : TEXCOORD0;
    };

    Varyings CloudVertex(uint id : SV_VertexID)
    {
        Varyings o;
        o.positionCS = GetFullScreenTriangleVertexPosition(id);
        o.uv = GetFullScreenTriangleTexCoord(id);
        return o;
    }

    // ---------- Noise that repeats, one layer of the 3D texture ----------
    float _CloudLayer;   // 0 to 1

    int3 Wrap(int3 c, int cells) { return (int3)((uint3)(c + cells) % (uint)cells); }   // c is never below -cells

    float Even(float3 p, int cells, uint seed)
    {
        p *= cells;
        float3 f = floor(p), t = p - f;
        t = t * t * (3 - 2 * t);
        float sum = 0;
        for (int k = 0; k < 8; k++)
        {
            int3 o = int3(k & 1, k >> 1 & 1, k >> 2);
            float3 w = lerp(1 - t, t, o);
            sum += w.x * w.y * w.z * Hash(Wrap((int3)f + o, cells), seed);
        }
        return sum;
    }

    // 1 in the middle of round heaps, 0 between them
    float Heaps(float3 p, int cells, uint seed)
    {
        p *= cells;
        float3 f = floor(p); float near = 1;
        for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++)
        {
            int3 c = (int3)f + int3(x, y, z), w = Wrap(c, cells);
            float3 d = c + float3(Hash(w, seed), Hash(w, seed + 1), Hash(w, seed + 2)) - p;
            near = min(near, dot(d, d));
        }
        return 1 - sqrt(near);
    }

    half4 NoiseFragment(Varyings i) : SV_Target
    {
        float3 p = float3(i.uv, _CloudLayer);
        float body = 0.6 * Heaps(p, 4, 31) + 0.28 * Heaps(p, 9, 41) + 0.12 * Even(p, 8, 51);
        float curls = 0.6 * Heaps(p, 6, 61) + 0.4 * Heaps(p, 13, 71);
        float place = 0.65 * Even(p, 8, 81) + 0.35 * Even(p, 19, 91);
        return half4(body, curls, place, 1);
    }

    // ---------- The sky ----------
    // Lengths are in units of the height of the cloud base. The ground is a ball, so the clouds sink towards the horizon.
    #define THICK 0.95
    #define BALL 26.0
    #define DENSE 26.0
    TEXTURE3D(_CloudNoise);
    float _CloudTime;
    half4 _CloudLit, _CloudShade;

    float Dense(float3 p, float high, bool fine)
    {
        p.xz += _CloudTime * float2(0.006, 0.0025);
        float place = SAMPLE_TEXTURE3D_LOD(_CloudNoise, sampler_LinearRepeat, float3(p.xz * 0.062, _CloudTime * 0.0004), 0).b;
        float cover = smoothstep(0.5 - 0.45 * _Weather.x, 0.68 - 0.4 * _Weather.x, place);
        if (cover <= 0) return 0;
        float top = lerp(0.3, 1, cover);
        float room = cover * smoothstep(0, 0.07, high) * (1 - smoothstep(0.35 * top, top, high));   // flat below, round above
        float body = SAMPLE_TEXTURE3D_LOD(_CloudNoise, sampler_LinearRepeat, p * 0.42, 0).r;
        float d = saturate((body - 1 + 0.85 * room) / 0.3);
        if (fine && d > 0) d = saturate(d - 0.45 * (1 - d) * (1 - SAMPLE_TEXTURE3D_LOD(_CloudNoise, sampler_LinearRepeat, p * 1.7, 0).g));
        return d;
    }

    float High(float3 p) { return (p.y + dot(p.xz, p.xz) / (2 * BALL) - 1) / THICK; }

    // Way along the ray to a height over the ball
    float Reach(float3 ray, float height)
    {
        float flat2 = dot(ray.xz, ray.xz) / BALL;
        return 2 * height / (ray.y + sqrt(ray.y * ray.y + 2 * height * flat2));
    }

    float4 DomeFragment(Varyings i) : SV_Target
    {
        float3 ray = CloudRay(i.uv);
        float start = Reach(ray, 1), wide = (Reach(ray, 1 + THICK) - start) / 72;
        float3 sun = _SunAt.xyz;
        float c = dot(ray, sun);
        float ahead = 0.8 + 0.5 * pow(saturate(c), 6) + 0.9 * pow(saturate(c), 60);   // bright rims before the sun
        float jump = Hash(int3((int2)i.positionCS.xy, 0), 5);

        float3 light = 0;
        float through = 1;
        for (int k = 0; k < 72 && through > 0.01; k++)
        {
            float3 p = ray * (start + (k + jump) * wide);
            float high = High(p), d = Dense(p, high, true);
            if (d <= 0) continue;
            float before = 0, far = 0.035;
            float3 q = p;
            for (int s = 0; s < 5; s++)   // cloud between here and the sun
            {
                q += sun * far;
                before += Dense(q, High(q), s < 2) * far;
                far *= 1.6;
            }
            before *= DENSE;
            float lit = 0.7 * exp(-0.55 * before) + 0.3 * exp(-0.12 * before);   // the second part has bounced around inside
            float stop = 1 - exp(-d * DENSE * wide);
            float3 here = _CloudShade.rgb * lerp(0.42, 0.8, saturate(high * 1.6)) + _CloudLit.rgb * lit * ahead + _SkyGlow.rgb * (0.5 - 0.3 * saturate(high));   // evening light from the horizon reaches the undersides
            light += through * stop * here;
            through *= 1 - stop;
        }
        float seen = exp(-0.13 * max(start - 2, 0)) * smoothstep(0, 0.07, ray.y);   // into the haze of the distance
        return float4(light, 1 - through) * seen;
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        Pass
        {
            Name "Noise"
            HLSLPROGRAM
            #pragma vertex CloudVertex
            #pragma fragment NoiseFragment
            ENDHLSL
        }
        Pass
        {
            Name "Dome"
            HLSLPROGRAM
            #pragma vertex CloudVertex
            #pragma fragment DomeFragment
            ENDHLSL
        }
    }
}
