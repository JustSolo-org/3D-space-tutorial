Shader "Custom/PlanetaryRing"
{
    Properties
    {
        _RingTex ("Ring Radial Texture", 2D) = "white" {}
        _Color ("Ring Tint", Color) = (0.95, 0.88, 0.76, 1)
        _InnerRadius ("Normalized Inner Radius", Range(0.1, 0.9)) = 0.45
        _OuterRadius ("Normalized Outer Radius", Range(0.2, 1.0)) = 0.98
        _Opacity ("Opacity", Range(0, 1)) = 0.9
        _PlanetCenter ("Planet World Center", Vector) = (0, 0, 0, 0)
        _PlanetRadius ("Planet World Radius", Float) = 900.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "PlanetaryRingPass"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 localPos   : TEXCOORD0;
                float3 worldPos   : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_RingTex);
            SAMPLER(sampler_RingTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _RingTex_ST;
                half4 _Color;
                float _InnerRadius;
                float _OuterRadius;
                float _Opacity;
                float4 _PlanetCenter;
                float _PlanetRadius;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.localPos = input.positionOS.xyz;
                output.worldPos = posInputs.positionWS;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                // Assumes ring mesh vertices occupy unit radius in XZ plane (0..1)
                float r = length(input.localPos.xz);
                float u = (r - _InnerRadius) / max(_OuterRadius - _InnerRadius, 0.001);
                if (u < 0.0 || u > 1.0) discard;

                half4 ringSample = SAMPLE_TEXTURE2D(_RingTex, sampler_RingTex, float2(u, 0.5));
                half alpha = ringSample.a * _Opacity;
                if (alpha < 0.01) discard;

                // Analytical planet shadow projection along Main Light direction
                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float3 rel = input.worldPos - _PlanetCenter.xyz;
                float proj = dot(rel, L);
                float shadowFactor = 1.0;
                if (proj < 0.0)
                {
                    float distToAxis = length(rel - L * proj);
                    shadowFactor = smoothstep(_PlanetRadius * 0.96, _PlanetRadius * 1.04, distToAxis);
                }

                half3 lit = ringSample.rgb * _Color.rgb * (mainLight.color * lerp(0.06, 1.0, shadowFactor));
                return half4(lit, alpha);
            }
            ENDHLSL
        }
    }
}
