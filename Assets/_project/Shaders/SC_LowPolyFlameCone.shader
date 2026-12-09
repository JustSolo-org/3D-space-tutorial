Shader "Custom/SC_LowPolyFlameCone"
{
    Properties
    {
        [HDR] _CoreColor ("Nozzle Core Color", Color) = (2.8, 1.8, 0.55, 1.0)
        [HDR] _OuterColor ("Flame Body Color", Color) = (2.2, 0.24, 0.02, 1.0)
        [HDR] _BoostColor ("Boost Flame Color", Color) = (3.4, 0.55, 0.08, 1.0)
        _Throttle ("Throttle (0-1)", Range(0, 1)) = 0.5
        _Afterburner ("Afterburner (0-1)", Range(0, 1)) = 0.0
        _ConeLength ("Cone Length", Float) = 4.8
        _BaseAlpha ("Base Opacity", Range(0, 1)) = 0.78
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
            Name "SC_LowPolyFlamePass"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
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
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float3 localPos    : TEXCOORD0;
                float3 worldPos    : TEXCOORD1;
                float3 worldNormal : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _OuterColor;
                half4 _BoostColor;
                float _Throttle;
                float _Afterburner;
                float _ConeLength;
                float _BaseAlpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                OUT.localPos = IN.positionOS.xyz;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.worldPos = posInputs.positionWS;
                OUT.worldNormal = normInputs.normalWS;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float along = saturate(-IN.localPos.z / max(0.1, _ConeLength));
                float3 viewDir = normalize(GetWorldSpaceViewDir(IN.worldPos));
                float ndotv = saturate(abs(dot(normalize(IN.worldNormal), viewDir)));

                half3 flameBody = lerp(_OuterColor.rgb, _BoostColor.rgb, _Afterburner);
                half3 col = lerp(_CoreColor.rgb, flameBody, smoothstep(0.0, 0.38, along));
                // Subtle low-poly facet contrast
                col *= (0.82 + 0.36 * ndotv);

                float tipFade = 1.0 - smoothstep(0.65, 1.0, along);
                float alpha = saturate(_BaseAlpha * (0.45 + 0.55 * _Throttle + 0.35 * _Afterburner) * tipFade);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
