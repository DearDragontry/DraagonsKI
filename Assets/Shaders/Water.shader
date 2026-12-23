// The lake: flat facets on waves, mirrored world from Lake.cs, lighter at the shore, small glints of the sun. Water.mat keeps it in the build.
Shader "Villages/Water"
{
    Properties
    {
        [MainColor] _BaseColor("Deep water", Color) = (0, 0, 1, 1)
        _ShoreColor("Shallow water", Color) = (1, 1, 1, 1)
        _Waves("Waves: calm up to z, fade length, height", Vector) = (0, 1, 0, 0)
        _Bed("Lake bed: z of the bend, height there, rise per metre in the lake, rise at the shore", Vector) = (0, -1, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        // no depth passes on purpose: the ambient occlusion would darken the water like solid ground
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex WaterVertex
            #pragma fragment WaterFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "SunShadow.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"
            #include "Patterns.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _ShoreColor;
            float4 _Waves;
            float4 _Bed;
            CBUFFER_END

            // set by Lake.cs
            TEXTURE2D(_MirrorTexture);
            float4x4 _MirrorView;   // world to the picture of the mirrored camera
            float4 _MirrorEye;      // w = 0: nothing is mirrored but the sky

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 toB : TEXCOORD1;   // xz from this corner to the two others of its triangle
                float2 toC : TEXCOORD2;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            float3 Raised(float3 p)
            {
                float t = _Time.y;
                float h = sin(dot(p.xz, float2(0.10, 0.44)) + t * 0.9) * 0.45
                        + sin(dot(p.xz, float2(-0.52, 0.58)) + t * 1.2) * 0.33
                        + sin(dot(p.xz, float2(0.95, 0.70)) - t * 1.5) * 0.22;
                p.y += h * _Waves.z * smoothstep(0, 1, (_Waves.x - p.z) / _Waves.y);
                return p;
            }

            Varyings WaterVertex(Attributes v)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                float3 b = Raised(p + float3(v.toB.x, 0, v.toB.y)), c = Raised(p + float3(v.toC.x, 0, v.toC.y));
                o.positionWS = Raised(p);
                o.normalWS = cross(b - o.positionWS, c - o.positionWS);
                o.normalWS = normalize(o.normalWS * (o.normalWS.y < 0 ? -1 : 1));
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            // What a ray off the water meets, as if it were far away.
            half3 Mirrored(float3 ray)
            {
                half3 sky = unity_FogColor.rgb;   // the same as the background of the camera
                if (_MirrorEye.w < 0.5) return sky;
                ray.y = max(ray.y, 0.01);
                float4 at = mul(_MirrorView, float4(_MirrorEye.xyz + ray * 100, 1));
                float2 uv = at.xy / at.w * 0.5 + 0.5, rim = saturate(min(uv, 1 - uv) * 25);
                return lerp(sky, SAMPLE_TEXTURE2D_LOD(_MirrorTexture, sampler_LinearClamp, uv, 0).rgb, at.w > 0 ? rim.x * rim.y : 0);
            }

            // Small triangles that tilt by chance and flash when they mirror the sun.
            float Glints(float3 p, float3 n, float3 view, float3 sun, float pixel)
            {
                const float perMetre = 5;
                float seen = saturate(2 - 3 * pixel * perMetre);
                if (seen <= 0) return 0;
                float2 q = p.xz * perMetre + 0.25 * sin(p.zx * 2.1);
                int3 cell = int3((int2)floor(q), frac(q.x) > frac(q.y));
                float turn = 6.2832 * Hash(cell, 1) + _Time.y * (0.8 + Hash(cell, 2));
                float3 tilted = normalize(n + float3(cos(turn), 0, sin(turn)) * 0.22 * Hash(cell, 3));
                return seen * smoothstep(0.990, 0.996, dot(reflect(-view, tilted), sun));
            }

            half4 WaterFragment(Varyings i) : SV_Target
            {
                float3 p = i.positionWS, n = normalize(i.normalWS), view = GetWorldSpaceNormalizeViewDir(p);
                float pixel = max(length(ddx(p)), length(ddy(p))), away = distance(p, _WorldSpaceCameraPos);
                shadowPixel = i.positionCS.xy;
                shadowFacet = float3(0, 1, 0);
                Light sun = GetMainLight(TransformWorldToShadowCoord(p), p, half4(1, 1, 1, 1));

                // the water itself
                float bed = _Bed.y + (p.z - _Bed.x) * (p.z < _Bed.x ? _Bed.z : _Bed.w);
                half3 color = lerp(_BaseColor.rgb, _ShoreColor.rgb, exp(-max(p.y - bed, 0) * 2.5));
                color *= sun.color * saturate(dot(n, sun.direction)) * lerp(0.6, 1, sun.shadowAttenuation) + SampleSH(n);

                // the mirror: calmer with the distance, or far facets would tear it to shreds
                float rough = 1 / (1 + away * 0.02);
                float3 calm = normalize(lerp(float3(0, 1, 0), n, 0.5 * rough));
                half fresnel = 0.04 + 0.86 * pow(1 - saturate(dot(view, normalize(lerp(float3(0, 1, 0), n, rough)))), 4);
                color = lerp(color, Mirrored(reflect(-view, calm)), fresnel);

                color += Glints(p, n, view, sun.direction, pixel) * sun.shadowAttenuation * sun.color * 1.2;
                return half4(BlendDistanceFog(color, i.positionCS), 1);
            }
            ENDHLSL
        }
    }
}
