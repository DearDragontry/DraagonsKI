// The waterfall: slivers of foam that fall faster and faster, frayed edges, the light of the village. Its mesh has metres along the water in uv.y.
// A place is counted in the seconds the water needs to get there, so everything that is even in that time stretches on the way down by itself.
// Drawn before the spray. Fall.mat keeps it in the build.
Shader "Villages/Fall"
{
    Properties
    {
        [MainColor] _BaseColor("Water", Color) = (0, 0, 1, 1)
        _FoamColor("Foam", Color) = (1, 1, 1, 1)
        _Size("Width, metres to the edge, metres to the lake", Vector) = (3.4, 8, 17.5, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-1" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex FallVertex
            #pragma fragment FallFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"
            #include "Patterns.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _FoamColor;
            float4 _Size;
            CBUFFER_END

            float _Stars;   // 1 at night, set by World.Sky

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Varyings FallVertex(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                return o;
            }

            // 1 on some of the slivers that come down, cells per metre across and per second along
            float Slivers(float2 place, float2 cells, float share, uint seed, float2 pixel)
            {
                float seen = saturate(2 - 2.5 * max(pixel.x * cells.x, pixel.y * cells.y));   // finer than a pixel it would only flicker
                return lerp(share, step(1 - share, Hash(Triangle(place * cells), seed)), seen);
            }

            half4 FallFragment(Varyings i) : SV_Target
            {
                const float start = 1.6, pull = 5;   // metres per second at the edge, and how much faster every second
                float down = i.uv.y - _Size.y, speed = sqrt(start * start + 2 * pull * max(down, 0));
                float2 place = float2(i.uv.x * _Size.x, down < 0 ? down / start : (speed - start) / pull);
                float2 pixel = float2(fwidth(place.x), fwidth(place.y));
                place.y -= _Time.y;

                float broad = Slivers(place, float2(1.7, 1.9), 0.42, 11, pixel), fine = Slivers(place + 7, float2(4.5, 3.6), 0.35, 23, pixel);
                float foot = smoothstep(4, 0.5, _Size.z - i.uv.y), lip = 1 - saturate(abs(down) * 1.4);
                float foam = saturate(0.42 * broad + 0.38 * fine + 0.55 * foot + 0.3 * lip);

                // the edges fray more the longer the water falls
                float edge = min(i.uv.x, 1 - i.uv.x) * _Size.x, torn = 0.12 + 0.5 * saturate(down * 0.15);
                float2 thread = Triangle(place * float2(3.2, 1.3)).xy;
                float fray = edge - torn * Hash(int3(thread, 5), 31);
                float alpha = smoothstep(-pixel.x, max(pixel.x, 0.05), fray) * lerp(0.62, 0.95, foam);

                float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS), n = normalize(i.normalWS);
                n *= dot(n, view) < 0 ? -1 : 1;
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half facing = dot(n, sun.direction) * 0.5 + 0.5;   // light goes through falling water
                half3 light = sun.color * facing * lerp(0.45, 1, sun.shadowAttenuation) + 1.25 * SampleSH(n);
                half3 color = lerp(_BaseColor.rgb * (1 - 0.4 * _Stars), _FoamColor.rgb, foam) * light;
                return half4(BlendDistanceFog(color, i.positionCS), alpha);
            }
            ENDHLSL
        }
    }
}
