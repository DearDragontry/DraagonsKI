// Gradient, sun, moon and a few stars. Sky.mat keeps it in the build.
Shader "Villages/Sky"
{
    SubShader
    {
        Tags { "RenderType" = "Background" "Queue" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex SkyVertex
            #pragma fragment SkyFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Patterns.hlsl"
            #include "Sky.hlsl"

            half4 _SunDisc, _MoonDisc;
            float _Stars;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 ray : TEXCOORD0;
            };

            Varyings SkyVertex(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.ray = positionOS.xyz;
                return o;
            }

            // 1 inside a disc of so many radians, with an edge of one pixel
            float Disc(float3 ray, float3 at, float radius, float pixel)
            {
                return smoothstep(-pixel, pixel, radius - length(ray - at));
            }

            float Stars(float3 ray, float pixel)
            {
                const float cells = 30;
                float3 p = ray * cells; int3 cell = (int3)floor(p);
                float chance = Hash(cell, 1);
                float3 at = 0.5 + 0.5 * (float3(Hash(cell, 2), Hash(cell, 3), Hash(cell, 4)) - 0.5);
                float size = lerp(0.04, 0.09, Hash(cell, 5)), edge = pixel * cells;
                float twinkle = 0.75 + 0.25 * sin(_Time.y * lerp(0.7, 2, Hash(cell, 6)) + 40 * chance);
                return step(0.86, chance) * smoothstep(-edge, edge, size - length(p - cell - at)) * twinkle * smoothstep(0.04, 0.3, ray.y);
            }

            half4 SkyFragment(Varyings i) : SV_Target
            {
                float3 ray = normalize(i.ray);
                float pixel = max(length(ddx(ray)), length(ddy(ray)));
                half3 color = SkyColor(ray);
                color += _SunDisc.rgb * Disc(ray, _SunAt.xyz, 0.04, pixel) * _SunAt.w;

                float moon = Disc(ray, _MoonAt.xyz, 0.032, pixel) * _MoonAt.w;
                float3 on = (ray - _MoonAt.xyz) / 0.032;   // place on the moon, for a few darker patches
                float patches = max(Disc(on, float3(0.1, 0.35, 0), 0.32, 0.05), max(Disc(on, float3(-0.35, -0.2, 0), 0.24, 0.05), Disc(on, float3(0.3, -0.4, 0), 0.18, 0.05)));
                if (_Stars > 0) color += _MoonDisc.rgb * Stars(ray, pixel) * _Stars * (1 - moon);
                color = lerp(color, _MoonDisc.rgb * (1 - 0.18 * patches), moon) + _MoonDisc.rgb * _MoonAt.w * 0.08 * pow(saturate(dot(ray, _MoonAt.xyz)), 60);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
