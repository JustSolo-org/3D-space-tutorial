Shader "Custom/SC_EngineHeatHaze"
{
    Properties
    {
        _NoiseTex ("Distortion Normal/Noise", 2D) = "gray" {}
        _DistortionStrength ("Distortion Strength", Range(0, 0.2)) = 0.04
        _ScrollSpeed ("Scroll Speed", Float) = 4.5
        _MaskFade ("Edge Fade", Range(0.2, 6.0)) = 2.0
        _Intensity ("Active Intensity", Range(0, 3)) = 1.5
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+5"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "SC_EngineHeatHazePass"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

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
                float4 screenPos   : TEXCOORD2;
                float2 uv          : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _NoiseTex_ST;
                float _DistortionStrength;
                float _ScrollSpeed;
                float _MaskFade;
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
                OUT.screenPos = ComputeScreenPos(posInputs.positionCS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float3 viewDir = normalize(GetWorldSpaceViewDir(IN.worldPos));
                float ndotv = saturate(dot(normalize(IN.worldNormal), viewDir));
                float edgeMask = pow(ndotv, _MaskFade) * (1.0 - IN.uv.y) * smoothstep(0.0, 0.15, IN.uv.y);

                float2 n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, IN.uv * _NoiseTex_ST.xy + float2(0.0, -_Time.y * _ScrollSpeed)).rg;
                float2 n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, IN.uv * _NoiseTex_ST.xy * 1.7 + float2(0.4, -_Time.y * _ScrollSpeed * 1.4)).rg;
                float2 offset = ((n1 + n2) - 1.0) * _DistortionStrength * edgeMask * _Intensity;

                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 0.0001);
                half3 bg = SampleSceneColor(saturate(screenUV + offset));
                return half4(bg, saturate(edgeMask * _Intensity));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
