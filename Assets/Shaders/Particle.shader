// Smoke, dust, chips, leaves and sparks: small facets in the colour of the particle, see Fx.cs. Also the flames, in the colour of their material.
// Particle.mat keeps it in the build.
Shader "Villages/Particle"
{
    Properties
    {
        [MainColor] _BaseColor("Color", Color) = (1, 1, 1, 1)
        [Toggle] _ZWrite("Writes depth", Float) = 0
        _Glow("Glow: 0 is lit by the sun, else the brightness of its own light", Float) = 0
        _Flame("Height of a flame: yellow below, red at the tip, 0 for none", Float) = 0
        _Soft("Metres in which it fades towards what lies behind it, 0 for a sharp edge", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex ParticleVertex
            #pragma fragment ParticleFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Glow, _Flame, _Soft;
            CBUFFER_END

            float _SoftAir;       // 0 at low quality: there is no depth picture then. Set by Options.Apply
            float4 _HazePlace;    // x: height of all water, set by World.Sky

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : COLOR;
            };

            Varyings ParticleVertex(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.color = v.color;
                return o;
            }

            // 0 where the particle touches something, 1 well in front of it. The water is not in the depth picture, so it is compared with its height.
            half Apart(Varyings i, float3 view)
            {
                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                float room = distance(ComputeWorldSpacePosition(uv, SampleSceneDepth(uv), UNITY_MATRIX_I_VP), _WorldSpaceCameraPos) - distance(i.positionWS, _WorldSpaceCameraPos);
                if (view.y > 0.01) room = min(room, (i.positionWS.y - _HazePlace.x) / view.y);
                return saturate(room / _Soft);
            }

            half4 ParticleFragment(Varyings i) : SV_Target
            {
                float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS), n = normalize(i.normalWS);
                n *= dot(n, view) < 0 ? -1 : 1;   // leaves have two sides
                half3 color = i.color.rgb * _BaseColor.rgb;   // already linear, the renderer does that
                half alpha = i.color.a * saturate(distance(i.positionWS, _WorldSpaceCameraPos) * 1.2 - 0.5);   // never right before the eyes
                if (_Soft > 0)
                {
                    alpha *= smoothstep(0, 0.6, dot(n, view));   // the facets at the rim are thinner
                    if (_SoftAir > 0) alpha *= Apart(i, view);
                }
                if (_Glow > 0)
                {
                    if (_Flame > 0) color *= lerp(half3(1, 0.95, 0.24), half3(0.75, 0.24, 0.1), saturate(i.positionWS.y / _Flame));
                    color *= _Glow * (0.35 + 0.65 * saturate(dot(n, view)));   // so that the facets show
                }
                else
                {
                    Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                    half facing = dot(n, sun.direction) * 0.5 + 0.5;   // light goes through smoke and leaves
                    color *= sun.color * facing * lerp(0.35, 1, sun.shadowAttenuation) + SampleSH(n);
                }
                return half4(BlendDistanceFog(color, i.positionCS), alpha);
            }
            ENDHLSL
        }
    }
}
