// Global illumination in the picture: every point looks around for lit surfaces near it and takes in their colour. See Bounce.cs.
Shader "Hidden/Villages/Bounce"
{
    HLSLINCLUDE
    #pragma target 4.5
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

    TEXTURE2D(_BouncePicture);
    TEXTURE2D(_BouncePast);     // the last frame, small
    float4x4 _BouncePastView;   // world to its picture
    #include "Bounce.hlsl"
    float2 _BounceStep;         // of the blur

    #define REACH 6.0     // metres
    #define SAMPLES 10
    #define FAR 90.0      // further away nobody sees it

    struct Varyings
    {
        float4 positionCS : SV_POSITION;
        float2 uv : TEXCOORD0;
    };

    Varyings BounceVertex(uint id : SV_VertexID)
    {
        Varyings o;
        o.positionCS = GetFullScreenTriangleVertexPosition(id);
        o.uv = GetFullScreenTriangleTexCoord(id);
        return o;
    }

    float3 Place(float2 uv, out float away)
    {
        float depth = SampleSceneDepth(uv);
        away = LinearEyeDepth(depth, _ZBufferParams);
        return ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
    }

    float4 Gather(Varyings i) : SV_Target
    {
        float away; float3 p = Place(i.uv, away);
        if (away > FAR) return float4(0, 0, 0, away);
        float3 n = SampleSceneNormals(i.uv);
        // sixteen starts in a square of four by four, the blur takes exactly their mean
        uint2 cell = (uint2)i.positionCS.xy & 3;
        uint x = cell.x ^ cell.y, y = cell.y, order = (x & 1) << 3 | (y & 1) << 2 | (x & 2) | (y & 2) >> 1;
        float start = (order + 0.5) / 16;
        float metre = 0.5 * UNITY_MATRIX_P._m11 * (UNITY_MATRIX_P._m11 < 0 ? -1 : 1) / away;   // on the screen, share of its height
        float reach = min(REACH, 0.45 / metre);

        float3 light = 0;
        for (int k = 0; k < SAMPLES; k++)
        {
            float share = (k + start) / SAMPLES, turn = 2.39996 * k + 6.28319 * start, r = reach * share;
            float2 uv = i.uv + float2(cos(turn) * _BounceSize.y / _BounceSize.x, sin(turn)) * r * metre;
            if (any(uv != saturate(uv))) continue;
            float there; float3 q = Place(uv, there);
            if (there > FAR) continue;   // the sky is in the ambient light
            float3 to = q - p, look = normalize(_WorldSpaceCameraPos - q); float d2 = dot(to, to); to /= sqrt(d2 + 1e-6);
            float3 m = SampleSceneNormals(uv);
            float faces = saturate(dot(n, to)) * saturate(-dot(m, to));
            if (faces <= 0) continue;
            float zoom = there / away;
            float area = 2 * PI * r * reach / SAMPLES * zoom * zoom / max(dot(m, look), 0.25);
            float weight = min(faces * area / (PI * (d2 + 0.1)), 3.0 / SAMPLES);   // a single near spot must not flash
            float2 past = ComputeNormalizedDeviceCoordinates(q, _BouncePastView);
            if (any(past != saturate(past))) continue;
            light += weight * SAMPLE_TEXTURE2D_LOD(_BouncePast, sampler_LinearClamp, past, 0).rgb;
        }
        return float4(light * (1 - smoothstep(0.6 * FAR, FAR, away)), away);
    }

    float4 Blur(Varyings i) : SV_Target
    {
        float2 at = i.uv; float here = SAMPLE_TEXTURE2D_LOD(_BouncePicture, sampler_PointClamp, at, 0).a, sum = 0;
        float3 n = SampleSceneNormals(at), all = 0;
        for (int k = -2; k <= 2; k++)   // half weight at both ends: every one of the four starts counts the same
        {
            float2 uv = at + k * _BounceStep * _BounceSize.zw;
            float4 one = SAMPLE_TEXTURE2D_LOD(_BouncePicture, sampler_PointClamp, uv, 0);
            float same = saturate(1.5 - abs(one.a - here) / (0.04 * here + 0.1)), flat = saturate(dot(n, SampleSceneNormals(uv)));
            float w = (abs(k) == 2 ? 0.5 : 1) * same * flat * flat * flat * flat + 1e-4;
            all += w * one.rgb; sum += w;
        }
        return float4(all / sum, here);
    }

    // The finished surfaces, small, for the next frame. Never brighter than sunlit white: flames would flicker on the walls.
    // What they had from this bounce is taken off again, for a surface of middling brightness, or closed rooms would grow brighter and brighter.
    float4 Keep(Varyings i) : SV_Target
    {
        float3 color = SAMPLE_TEXTURE2D_LOD(_BouncePicture, sampler_LinearClamp, i.uv, 0).rgb;
        return float4(clamp(color - 0.4 * _BounceOn * SAMPLE_TEXTURE2D_LOD(_BounceLight, sampler_PointClamp, i.uv, 0).rgb, 0, 1), 1);
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        Pass
        {
            Name "Gather"
            HLSLPROGRAM
            #pragma vertex BounceVertex
            #pragma fragment Gather
            ENDHLSL
        }
        Pass
        {
            Name "Blur"
            HLSLPROGRAM
            #pragma vertex BounceVertex
            #pragma fragment Blur
            ENDHLSL
        }
        Pass
        {
            Name "Keep"
            HLSLPROGRAM
            #pragma vertex BounceVertex
            #pragma fragment Keep
            ENDHLSL
        }
    }
}
