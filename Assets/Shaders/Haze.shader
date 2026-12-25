// Light in the air: how much sun, moon and fire the haze between the eye and the picture sends to the eye. See Haze.cs.
Shader "Hidden/Villages/Haze"
{
    HLSLINCLUDE
    #pragma target 4.5
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
    #include "Patterns.hlsl"

    // set by World.Light
    half4 _HazeSun;      // light of sun or moon, w: haze per metre
    half4 _HazeMist;     // colour of the mist at dawn and dusk, w: mist per metre
    float4 _HazeFire;    // colour and strength of the campfire, w: height of its light
    float4 _HazePlace;   // height of the lake, z of the shore, 1 by day and 0 with a low sun or at night
    // set by Lake.cs
    TEXTURE2D(_HazeStream);    // currents of river, brook and pond, blue: metres from the bank into the water
    float4 _HazeStreamArea;
    // set by Haze.cs
    float4 _HazeSize;    // of the small picture
    float2 _HazeStep;    // direction of the blur
    TEXTURE2D(_HazePicture);

    #define REACH 65.0   // further away only the fog of the distance

    struct Varyings
    {
        float4 positionCS : SV_POSITION;
        float2 uv : TEXCOORD0;
    };

    Varyings HazeVertex(uint id : SV_VertexID)
    {
        Varyings o;
        o.positionCS = GetFullScreenTriangleVertexPosition(id);
        o.uv = GetFullScreenTriangleTexCoord(id);
        return o;
    }

    // Metres along the ray to what is seen there. The lake is not in the depth picture, so the ray ends at its level.
    float Seen(float2 uv, out float3 ray)
    {
        float3 at = ComputeWorldSpacePosition(uv, SampleSceneDepth(uv), UNITY_MATRIX_I_VP) - _WorldSpaceCameraPos;
        float far = length(at);
        ray = at / far;
        if (ray.y < 0 && _WorldSpaceCameraPos.y > _HazePlace.x) far = min(far, (_HazePlace.x - _WorldSpaceCameraPos.y) / ray.y);
        return min(far, REACH);
    }

    float Seen(float2 uv) { float3 ray; return Seen(uv, ray); }

    // 1 for pixels of the same thing, 0 across an edge
    float Same(float a, float b) { return saturate(1.5 - abs(a - b) / (0.04 * min(a, b) + 0.1)) + 1e-4; }

    half4 March(Varyings i) : SV_Target
    {
        float3 ray, eye = _WorldSpaceCameraPos;
        float far = Seen(i.uv, ray);
        int steps = lerp(20, 12, _HazePlace.z);   // the thin haze of the day needs fewer
        // sixteen starting points in a square of four by four, the blur takes exactly their mean
        uint2 cell = (uint2)i.positionCS.xy & 3;
        uint x = cell.x ^ cell.y, y = cell.y, order = (x & 1) << 3 | (y & 1) << 2 | (x & 2) | (y & 2) >> 1;
        float start = (order + 0.5) / 16;

        half3 light = 0;
        float air = 0, shade = 0;
        float through = 1, before = 0;
        for (int k = 0; k < steps; k++)
        {
            float u = (k + 1.0) / steps, end = far * u * lerp(u, 1, 0.4), wide = end - before;   // shorter steps near the eye
            float away = before + wide * start;
            float3 p = eye + ray * away;
            before = end;
            float lit = SampleMainLightRealtimeShadow(TransformWorldToShadowCoord(p, true), true);
            float thin = _HazeSun.w * exp(-max(p.y, 0) / 9 - away / 22) *   // thinner far away: beams near the eye, a clear distance
                (0.55 + 0.9 * Noise(p.xz * 0.16 + _Time.y * float2(0.12, 0.05), 11));
            float mist = 0;
            if (_HazeMist.w > 0)
            {
                float lake = smoothstep(14, -2, p.z - _HazePlace.y), wood = smoothstep(62, 90, length(p.xz - float2(14, 46)));
                float bank = Noise(p.xz * 0.11 + _Time.y * float2(0.05, 0.02), 12);
                float river = smoothstep(-5, 1.5, SAMPLE_TEXTURE2D_LOD(_HazeStream, sampler_LinearClamp, (p.xz - _HazeStreamArea.xy) * _HazeStreamArea.zw, 0).b);
                float high = max(p.y, 0);   // between the houses it lies lower, below the windows
                mist = _HazeMist.w * max(max(lake, 0.55 * wood) * exp(-high / 1.1), 0.8 * river * exp(-high / 0.7)) * smoothstep(0.2, 0.8, bank);
            }
            air += thin * wide; shade += thin * wide * (1 - lit);
            float stop = 1 - exp(-mist * wide);
            light += through * (_HazeSun.rgb * lit * (thin * wide + 0.35 * stop) + _HazeMist.rgb * stop);
            through *= 1 - stop;
        }
        // haze sends light mostly onwards, so it is bright towards the sun (Henyey-Greenstein, and a little to all sides)
        // the mist's own colour goes to all sides, near enough the same here
        float c = dot(ray, _MainLightPosition.xyz);
        const float g = 0.68;
        float ahead = (1 - g * g) / pow(abs(1 + g * g - 2 * g * c), 1.5);
        half3 mistOnly = _HazeMist.rgb * (1 - through);
        // by day beams only: hardly a veil in the open, more light where the ray passes through shade
        float beam = lerp(1, 0.35 + 3 * shade / max(air, 1e-5), _HazePlace.z);
        light = (light - mistOnly) * (0.05 + 0.3 * ahead) * beam + mistOnly;

        // the campfire: the sum over the ray of 1 / distance squared, without steps
        float3 fire = float3(0, _HazeFire.w, 0) - eye;
        float along = dot(fire, ray), aside = sqrt(max(dot(fire, fire) - along * along, 0) + 0.15);
        light += _HazeFire.rgb * max((atan((far - along) / aside) + atan(along / aside)) / aside - 0.22, 0);
        return half4(light, through);
    }

    half4 Blur(Varyings i) : SV_Target
    {
        float here = Seen(i.uv), sum = 0;
        half4 all = 0;
        for (int k = -2; k <= 2; k++)   // half weight at both ends: every one of the four starting points counts the same
        {
            float2 uv = i.uv + k * _HazeStep * _HazeSize.zw;
            float w = (abs(k) == 2 ? 0.5 : 1) * Same(here, Seen(uv));
            all += w * SAMPLE_TEXTURE2D_LOD(_HazePicture, sampler_PointClamp, uv, 0);
            sum += w;
        }
        return all / sum;
    }

    half4 Lay(Varyings i) : SV_Target
    {
        float here = Seen(i.uv), sum = 0;
        float2 at = i.uv * _HazeSize.xy - 0.5, low = floor(at), t = at - low;
        half4 all = 0;
        for (int k = 0; k < 4; k++)
        {
            float2 o = float2(k & 1, k >> 1), uv = (low + o + 0.5) * _HazeSize.zw;
            float2 side = lerp(1 - t, t, o);
            float w = (side.x * side.y + 1e-3) * Same(here, Seen(uv));
            all += w * SAMPLE_TEXTURE2D_LOD(_HazePicture, sampler_PointClamp, uv, 0);
            sum += w;
        }
        return all / sum;
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        Pass
        {
            Name "March"
            HLSLPROGRAM
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma vertex HazeVertex
            #pragma fragment March
            ENDHLSL
        }
        Pass
        {
            Name "Blur"
            HLSLPROGRAM
            #pragma vertex HazeVertex
            #pragma fragment Blur
            ENDHLSL
        }
        Pass
        {
            Name "Lay over the picture"
            Blend One SrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex HazeVertex
            #pragma fragment Lay
            ENDHLSL
        }
    }
}
