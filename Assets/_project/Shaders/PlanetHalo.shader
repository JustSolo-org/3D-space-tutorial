Shader "Custom/PlanetHalo"
{
    Properties
    {
        [HDR] _HaloColor ("Halo Color", Color) = (0.32, 0.72, 1.6, 1)
        _HaloPower ("Rim Sharpness", Range(1, 10)) = 4.2
        _HaloIntensity ("Halo Intensity", Range(0, 4)) = 1.4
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
            Name "PlanetHaloPass"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha One
            ZWrite Off
            Cull Front

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float3 worldPos    : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _HaloColor;
                float _HaloPower;
                float _HaloIntensity;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.worldPos = posInputs.positionWS;
                output.worldNormal = normInputs.normalWS;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                // Inside-out back-face shell: normal points outward, view points from eye to worldPos
                float3 N = normalize(input.worldNormal);
                float3 V = normalize(GetWorldSpaceViewDir(input.worldPos));

                // Because Cull Front draws backfaces, dot(N, -V) is positive; fades toward outer silhouette edge
                float rim = saturate(dot(N, -V));
                float scatter = pow(rim, _HaloPower);

                Light mainLight = GetMainLight();
                float dayMask = smoothstep(-0.25, 0.45, dot(N, normalize(mainLight.direction)));

                half alpha = saturate(scatter * _HaloIntensity * (dayMask * 0.9 + 0.05));
                return half4(_HaloColor.rgb * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
