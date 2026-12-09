Shader "Custom/SC_BoostSlipstream"
{
    Properties
    {
        [HDR] _CoreColor ("Bow Shock Color", Color) = (0.55, 0.92, 1.85, 1.0)
        [HDR] _StreakColor ("Wake Streak Color", Color) = (0.18, 0.55, 1.35, 1.0)
        _MainTex ("Wake Texture (Optional)", 2D) = "white" {}
        _BoostAmount ("Boost Amount (0-1)", Range(0, 1)) = 1.0
        _FresnelPower ("Fresnel Rim Power", Range(0.5, 6.0)) = 2.1
        _ScrollSpeed ("Stream Scroll Speed", Float) = 3.2
        _NoseZ ("Nose Bow Z", Float) = 7.4
        _TailFadeStartZ ("Tail Fade Start Z", Float) = 1.0
        _TailEndZ ("Tail End Z", Float) = -14.8
        _BaseAlpha ("Base Opacity", Range(0, 1)) = 0.72
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+10"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "SC_BoostSlipstreamPass"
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
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float3 localPos    : TEXCOORD0;
                float3 worldPos    : TEXCOORD1;
                float3 worldNormal : TEXCOORD2;
                float2 uv          : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _StreakColor;
                float4 _MainTex_ST;
                float _BoostAmount;
                float _FresnelPower;
                float _ScrollSpeed;
                float _NoseZ;
                float _TailFadeStartZ;
                float _TailEndZ;
                float _BaseAlpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                // Subtle shockwave bow ripple when boosting
                float3 pos = IN.positionOS.xyz;
                float ripple = sin(pos.z * 1.4 + _Time.y * _ScrollSpeed * 4.0) * 0.06 * _BoostAmount;
                pos.xy *= (1.0 + ripple);

                OUT.localPos = pos;
                VertexPositionInputs posInputs = GetVertexPositionInputs(pos);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.worldPos = posInputs.positionWS;
                OUT.worldNormal = normInputs.normalWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                if (_BoostAmount <= 0.01) discard;

                float3 viewDir = normalize(GetWorldSpaceViewDir(IN.worldPos));
                float3 normalWS = normalize(IN.worldNormal);
                float fresnel = pow(saturate(1.0 - abs(dot(normalWS, viewDir))), _FresnelPower);

                // Axial fade: strong translucent shell at bow/nose (+Z), smoothly fading out along trailing wake (-Z)
                float axialFade = smoothstep(_TailEndZ, _TailFadeStartZ, IN.localPos.z);
                float bowHighlight = smoothstep(_TailFadeStartZ - 2.0, _NoseZ, IN.localPos.z);

                // Scrolling slipstream streaks
                float angle = atan2(IN.localPos.y, IN.localPos.x);
                float2 streakUv = float2(angle * 1.9 + IN.uv.x, IN.localPos.z * 0.14 + _Time.y * _ScrollSpeed);
                half texSample = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, streakUv).r;
                float bands = 0.65 + 0.35 * sin(angle * 10.0 + sin(IN.localPos.z * 0.8 + _Time.y * _ScrollSpeed * 2.5));
                float streak = saturate(texSample * 0.7 + bands * 0.45);

                half3 col = lerp(_StreakColor.rgb, _CoreColor.rgb, saturate(fresnel * 0.75 + bowHighlight * 0.65));
                col *= (0.75 + 0.5 * streak);

                // Crisp rim + soft interior fill at the bow shock, fading completely at tail
                float shellFill = lerp(0.14, 0.48, bowHighlight);
                float alpha = saturate((shellFill + fresnel * 0.85) * streak) * axialFade * _BaseAlpha * _BoostAmount;

                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
