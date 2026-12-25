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

            half4 _SunDisc, _MoonDisc, _CloudLit, _CloudShade;   // _CloudLit.w: how much there is to see of them
            float _Stars;
            // set by Clouds.cs
            TEXTURE2D(_CloudNow);
            TEXTURE2D(_CloudBefore);
            float _CloudDome, _CloudFade;   // 1 when there are clouds with a body, and how far the last picture of them has come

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

            // About every ten seconds one star falls: a short line with a fading tail, for nine tenths of a second.
            float Falling(float3 ray, float pixel)
            {
                float t = frac(_Time.y / 10) * 10; int3 turn = int3(floor(_Time.y / 10), 3, 5); if (t > 0.9) return 0;
                float round = 6.2832 * Hash(turn, 7), slope = 6.2832 * Hash(turn, 9);
                float3 from = normalize(float3(cos(round), 0.35 + 0.6 * Hash(turn, 8), sin(round)));
                float3 side = normalize(cross(from, float3(0, 1, 0))), way = normalize(side * cos(slope) - cross(side, from) * abs(sin(slope)));
                float3 q = ray - from; float along = dot(q, way), head = 0.55 * t;
                return smoothstep(head - 0.16, head, along) * step(along, head) * smoothstep(0.0012 + pixel, 0.0012, length(q - way * along)) * sin(3.1416 * t / 0.9) * step(0, dot(ray, from));
            }

            float CloudAt(float2 corner) { return 0.7 * Noise(corner * 0.17, 21) + 0.3 * Noise(corner * 0.47, 22); }

            // Clouds as if cut from paper: a slowly drifting net of triangles, their edge runs straight through every triangle.
            half4 Clouds(float3 ray, float pixel)
            {
                float wide = 4.4 / (ray.y + 0.12);
                float2 p = ray.xz * wide * float2(0.8, 1.25) + _Time.y * float2(0.02, 0.008);
                float2 cell = floor(p), f = p - cell; bool under = f.x > f.y;
                float a = CloudAt(cell), b = CloudAt(cell + 1), c = CloudAt(cell + (under ? float2(1, 0) : float2(0, 1)));
                float at = under ? a * (1 - f.x) + c * (f.x - f.y) + b * f.y : a * (1 - f.y) + c * (f.y - f.x) + b * f.x;
                float edge = pixel * wide * 0.25, cover = smoothstep(-edge, edge, at - 0.6 + 0.35 * _Weather.x);
                float facet = Hash(int3((int2)cell, under), 23);
                half3 color = lerp(_CloudLit.rgb, _CloudShade.rgb, saturate((at - 0.6) * 5) * 0.55 + 0.35 * facet);
                return half4(color, cover * smoothstep(0.05, 0.25, ray.y) * _CloudLit.w);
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
                if (_Stars > 0) color += _MoonDisc.rgb * (Stars(ray, pixel) + Falling(ray, pixel)) * _Stars * (1 - moon);
                color = lerp(color, _MoonDisc.rgb * (1 - 0.4 * patches), moon) + _MoonDisc.rgb * _MoonAt.w * 0.08 * pow(saturate(dot(ray, _MoonAt.xyz)), 60);
                if (_CloudDome > 0 && ray.y > 0)
                {
                    float2 uv = CloudPlace(ray);
                    half4 cloud = _CloudLit.w * lerp(SAMPLE_TEXTURE2D_LOD(_CloudBefore, sampler_LinearClamp, uv, 0), SAMPLE_TEXTURE2D_LOD(_CloudNow, sampler_LinearClamp, uv, 0), _CloudFade);
                    color = color * (1 - cloud.a) + cloud.rgb;
                }
                else if (_CloudLit.w > 0 && ray.y > 0.05) { half4 cloud = Clouds(ray, pixel); color = lerp(color, cloud.rgb, cloud.a); }
                if (_Weather.z > 0 && _SunAt.w > 0)   // a rainbow stands 42 degrees around the point opposite the sun, red outside
                {
                    float at = (degrees(acos(clamp(-dot(ray, _SunAt.xyz), -1, 1))) - 40) / 3.4;
                    half3 hue = saturate(1.6 - 3.2 * abs(at - half3(0.8, 0.5, 0.2)));
                    color += hue * _SkyTop.rgb * (0.85 * _Weather.z * smoothstep(0, 0.15, ray.y) * (1 - 0.35 * saturate(ray.y)));
                }
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
