Shader "Custom/SC_PlasmaBolt"
{
    Properties
    {
        [HDR] _CoreColor ("Hot Core Color", Color) = (2.8, 3.0, 3.2, 1.0)
        [HDR] _SheathColor ("Plasma Sheath Color", Color) = (0.2, 1.4, 3.0, 1.0)
        _CoreWidth ("Core Sharpness", Range(0.5, 8.0)) = 3.2
        _FresnelPower ("Sheath Fresnel Power", Range(0.2, 6.0)) = 1.6
        _PulseSpeed ("Plasma Pulse Speed", Float) = 18.0
        _NoiseTex ("Energy Noise", 2D) = "white" {}
        _Intensity ("Global HDR Multiplier", Range(0.2, 5.0)) = 1.6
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
            Name "SC_PlasmaBoltPass"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float3 worldPos    : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
                float2 uv          : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _SheathColor;
                float4 _NoiseTex_ST;
                float _CoreWidth;
                float _FresnelPower;
                float _PulseSpeed;
                float _Intensity;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.worldPos = posInputs.positionWS;
                OUT.worldNormal = normalize(normInputs.normalWS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float3 viewDir = normalize(GetWorldSpaceViewDir(IN.worldPos));
                float ndotv = saturate(abs(dot(normalize(IN.worldNormal), viewDir)));

                float core = pow(ndotv, _CoreWidth);
                float sheath = pow(ndotv, max(0.2, _FresnelPower * 0.5)) * (1.0 - core * 0.5);

                float2 noiseUV = IN.uv * _NoiseTex_ST.xy + float2(0.0, -_Time.y * _PulseSpeed * 0.15);
                float energy = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, noiseUV).r;
                float flicker = 0.88 + 0.24 * sin(_Time.y * _PulseSpeed + energy * 6.28);

                float3 col = (_CoreColor.rgb * core + _SheathColor.rgb * sheath * (0.75 + 0.5 * energy)) * _Intensity * flicker;
                float alpha = saturate(core + sheath * 0.85);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
