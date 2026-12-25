// The lake: flat facets on waves, mirrored world from Lake.cs, a current from Flow.cs that carries ripples, streaks and foam, small glints of the sun.
// Water.mat keeps it in the build.
Shader "Villages/Water"
{
    Properties
    {
        [MainColor] _BaseColor("Deep water", Color) = (0, 0, 1, 1)
        _ShoreColor("Shallow water", Color) = (1, 1, 1, 1)
        _FoamColor("Foam", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _FlowMap("Current: metres per second in x and z, metres to the bank, foam", 2D) = "black" {}
        _FlowArea("Current: corner x, corner z, 1 / size", Vector) = (0, 0, 1, 1)
        [NoScaleOffset] _StreamMap("The same for river, brook and pond", 2D) = "black" {}
        _StreamArea("Their corner and size", Vector) = (0, 0, 1, 1)
        _Waves("Waves: calm up to z, fade length, height", Vector) = (0, 1, 0, 0)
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
            #include "Sky.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _ShoreColor;
            half4 _FoamColor;
            float4 _FlowArea;
            float4 _Waves;
            float4 _StreamArea;
            CBUFFER_END

            TEXTURE2D(_FlowMap);
            TEXTURE2D(_StreamMap);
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
                ray.y = max(ray.y, 0.01);
                half3 sky = SkyColor(normalize(ray));
                if (_MirrorEye.w < 0.5) return sky;
                float4 at = mul(_MirrorView, float4(_MirrorEye.xyz + ray * 100, 1));
                float2 uv = at.xy / at.w * 0.5 + 0.5, rim = saturate(min(uv, 1 - uv) * 25);
                return lerp(sky, SAMPLE_TEXTURE2D_LOD(_MirrorTexture, sampler_LinearClamp, uv, 0).rgb, at.w > 0 ? rim.x * rim.y : 0);
            }

            float _Stars;   // 1 at night, set by World.Sky

            struct Drift
            {
                float2 tilt;     // slope of the ripples
                float streak;    // 1 on lighter slivers of water
                float foam;      // 0 to 1, how much foam wants to be here
            };

            // What the current carries along. Two copies of the pattern drift for a while and start again, each while only the other is seen.
            // Every place does that at its own time, and every time with a new pattern, so the lake does not pulse.
            Drift Carried(float2 p, float2 flow, float pixel)
            {
                const float period = 4;
                Drift o = (Drift)0;
                // neighbours start again at different times. In the fast river they may differ only slowly, or the pattern winds up into whirls
                float clock = _Time.y / period + lerp(2 * Noise(p * 0.35, 5), 1.5 * Noise(p * 0.1, 5), saturate((p.y - _Waves.x) * 0.1)), strength = saturate(length(flow) * 3);
                float3 seen = saturate(2 - 2.5 * pixel * float3(2.4, 3.6, 4));   // finer than a pixel it would only flicker
                if (seen.x <= 0) return o;
                for (int i = 0; i < 2; i++)
                {
                    float turn = clock + 0.5 * i, at = frac(turn), weight = 1 - abs(2 * at - 1);
                    float2 q = p - flow * (at - 0.5) * period;
                    uint seed = 2 * ((uint)(int)floor(turn) & 1023) + i;
                    int3 ripple = Triangle(q * float2(1.3, 2.4));
                    o.tilt += weight * (float2(Hash(ripple, seed + 7), Hash(ripple, seed + 9001)) - 0.5);
                    o.streak += weight * step(0.9, Hash(Triangle(q * float2(0.75, 3.6) + 40), seed + 7));
                    o.foam += weight * Hash(Triangle(q * float2(3, 4)), seed + 7);
                }
                o.tilt *= seen.x * lerp(0.35, 1, strength);
                o.streak *= seen.y * strength;
                o.foam = lerp(0.5, o.foam, seen.z);
                return o;
            }

            // Tiny ripples that flash for a moment when they mirror the sun.
            float Glints(float2 p, float3 n, float3 view, float3 sun, float pixel)
            {
                const float perMetre = 13;
                float seen = saturate(2 - 2.5 * pixel * perMetre) * (1 - smoothstep(0.35, 0.65, view.y));
                if (seen <= 0) return 0;
                int3 cell = Triangle(p * perMetre * float2(0.7, 1.3));
                float life = _Time.y * lerp(0.25, 0.5, Hash(cell, 2)) + Hash(cell, 1), flash = sin(3.1416 * frac(life));
                float turn = 6.2832 * Hash(cell, 100 + ((uint)(int)floor(life) & 1023));
                float3 tilted = normalize(n + float3(cos(turn), 0, sin(turn)) * 0.24 * Hash(cell, 3));
                return seen * flash * flash * smoothstep(0.988, 0.997, dot(reflect(-view, tilted), sun));
            }

            // 1 on the rings that drops of rain leave
            float Rings(float2 p, float pixel)
            {
                float2 q = p * 1.7; int2 cell = (int2)floor(q); float life = _Time.y * 1.2 + Hash(int3(cell, 0), 31), old = frac(life); uint turn = (uint)(int)floor(life) & 1023;
                float2 at = cell + 0.35 + 0.3 * float2(Hash(int3(cell, 1), turn), Hash(int3(cell, 2), turn));
                float edge = max(0.05, pixel * 3);
                return (1 - smoothstep(0, edge, abs(length(q - at) - 0.33 * old))) * (1 - old) * step(Hash(int3(cell, 3), turn), _Weather.x) * saturate(2 - pixel * 8);
            }

            half4 WaterFragment(Varyings i) : SV_Target
            {
                float3 p = i.positionWS, n = normalize(i.normalWS), view = GetWorldSpaceNormalizeViewDir(p);
                float pixel = max(length(ddx(p)), length(ddy(p))), away = distance(p, _WorldSpaceCameraPos);
                shadowPixel = i.positionCS.xy;
                shadowFacet = float3(0, 1, 0);
                Light sun = GetMainLight(TransformWorldToShadowCoord(p), p, half4(1, 1, 1, 1));
                float4 flow = SAMPLE_TEXTURE2D_LOD(_FlowMap, sampler_LinearClamp, (p.xz - _FlowArea.xy) * _FlowArea.zw, 0);
                flow = lerp(flow, SAMPLE_TEXTURE2D_LOD(_StreamMap, sampler_LinearClamp, (p.xz - _StreamArea.xy) * _StreamArea.zw, 0), saturate((p.z - _Waves.x) * 0.25 + 0.5));
                bool rich = _PatternDetail > 0.5;   // not at Niedrig
                Drift drift = (Drift)0;
                drift.foam = 0.5;
                if (rich) drift = Carried(p.xz, flow.xy, pixel);

                // the water itself
                float deep = 1.5 * smoothstep(0, 3.4, flow.z);   // like Land.Bed
                half3 color = lerp(_BaseColor.rgb, _ShoreColor.rgb, exp(-deep * 2.5));
                color = lerp(color, _ShoreColor.rgb, 0.22 * drift.streak);
                half3 light = sun.color * saturate(dot(n, sun.direction)) * lerp(0.6, 1, sun.shadowAttenuation) + SampleSH(n);
                color *= light * (1 - 0.6 * _Stars);   // deep water swallows moonlight, or the lake would outshine the sky

                float3 ripple = float3(drift.tilt.x, 0, drift.tilt.y) / (1 + away * 0.06);

                // the mirror: calmer with the distance, or far facets would tear it to shreds
                float rough = 1 / (1 + away * 0.02);
                float3 calm = normalize(lerp(float3(0, 1, 0), n, 0.5 * rough) + ripple * 0.1);
                half fresnel = 0.04 + 0.86 * pow(1 - saturate(dot(view, normalize(lerp(float3(0, 1, 0), n, rough) + ripple * 0.16))), 4);
                color = lerp(color, Mirrored(reflect(-view, calm)), fresnel);

                if (_Weather.x > 0) color += 0.55 * light * Rings(p.xz, pixel);

                // foam: a broken line that laps at the bank, rings and wakes from the map
                float lap = 0.06 + 0.04 * sin(_Time.y * 0.8 + 6 * Noise(p.xz * 0.5, 3));
                float torn = saturate(6 * drift.foam - 2.7), edge = lap * torn - flow.z, near = max(pixel, 0.01);   // the map is coarse: at the bank itself its distance can be below 0
                float foam = max(torn * smoothstep(-near, near, edge), smoothstep(0, 0.12, drift.foam + 0.75 * flow.w - 1.02));
                color = lerp(color, _FoamColor.rgb * light, 0.5 * foam * saturate(2 - pixel * 12));

                if (rich) color += Glints(p.xz, n + ripple * 0.1, view, sun.direction, pixel) * sun.shadowAttenuation * sun.color * half3(2.6, 2.1, 1.3);
                return half4(BlendDistanceFog(color, i.positionCS), 1);
            }
            ENDHLSL
        }
    }
}
