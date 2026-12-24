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

            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Glow, _Flame;
            CBUFFER_END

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

            half4 ParticleFragment(Varyings i) : SV_Target
            {
                float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS), n = normalize(i.normalWS);
                n *= dot(n, view) < 0 ? -1 : 1;   // leaves have two sides
                half3 color = i.color.rgb * _BaseColor.rgb;   // already linear, the renderer does that
                half alpha = i.color.a * saturate(distance(i.positionWS, _WorldSpaceCameraPos) * 1.2 - 0.5);   // never right before the eyes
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
