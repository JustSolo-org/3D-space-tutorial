Shader "Custom/SC_EnginePlume"
{
    Properties
    {
        [HDR] _CoreColor ("Inner Core Color", Color) = (1.2, 2.2, 4.0, 1.0)
        [HDR] _OuterColor ("Outer Exhaust Color", Color) = (0.05, 0.45, 1.6, 1.0)
        [HDR] _BoostColor ("Afterburner Color", Color) = (0.45, 0.85, 4.5, 1.0)
        _NoiseTex ("Plume Noise", 2D) = "gray" {}
        _Throttle ("Throttle (0-1)", Range(0, 1)) = 0.5
        _Afterburner ("Afterburner (0-1)", Range(0, 1)) = 0.0
        _ScrollSpeed ("Exhaust Flow Speed", Float) = 8.0
        _DiamondCount ("Shock Diamond Rings", Range(1, 12)) = 6.0
        _FresnelEdge ("Edge Softness", Range(0.2, 6.0)) = 1.8
        _StreakIntensity ("Ion Streak Intensity", Range(0, 2)) = 1.2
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
            Name "SC_EnginePlumePass"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha One
            ZWrite Off
            Cull Off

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
                half4 _OuterColor;
                half4 _BoostColor;
                float4 _NoiseTex_ST;
                float _Throttle;
                float _Afterburner;
                float _ScrollSpeed;
                float _DiamondCount;
                float _FresnelEdge;
                float _StreakIntensity;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float3 pos = IN.positionOS.xyz;
                // Axial stretch with throttle + boost (elongates plume under thrust)
                float stretch = lerp(0.5, 1.0, saturate(_Throttle)) + _Afterburner * 0.8;
                pos.z *= stretch;

                VertexPositionInputs posInputs = GetVertexPositionInputs(pos);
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
                float edgeFade = pow(ndotv, _FresnelEdge);

                // Axial position: 0 = nozzle (tail of ship), 1 = tapered tip (far end)
                float along = saturate(IN.uv.y);

                // Smooth axial tip fade: bright at nozzle, fading toward tail
                float tipFade = 1.0 - smoothstep(0.0, 0.12, along);
                // Extra falloff near the extreme tail so it never pops
                tipFade *= smoothstep(0.85, 1.0, 1.0 - along);

                // Animated scrolling noise for ionized plasma texture
                float speed = _ScrollSpeed * (1.0 + _Throttle + _Afterburner * 1.8);
                float n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(IN.uv.x * 2.5, along * 3.0 - _Time.y * speed)).r;
                float n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(IN.uv.x * 4.0 + 0.5, along * 5.0 - _Time.y * speed * 1.5)).r;
                float n3 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(IN.uv.x * 1.5 + 1.2, along * 2.0 - _Time.y * speed * 0.7)).r;
                float turbulence = saturate(n1 * 0.5 + n2 * 0.35 + n3 * 0.15);

                // Ionized plasma streaks: streaky noise along the flow direction
                float streakCoord = along * 8.0 - _Time.y * speed * 2.0;
                float streak = abs(sin(streakCoord)) * turbulence;
                float ionStreaks = pow(saturate(streak * _StreakIntensity), 2.2);

                // Mach shock diamonds: animated concentric rings that pulse under boost
                float diamondPhase = along * _DiamondCount * 6.28318 - _Time.y * (10.0 + 25.0 * _Afterburner);
                float diamondWave = pow(saturate(sin(diamondPhase) * 0.5 + 0.5), 5.0);
                // Diamonds strongest at mid-plume, fade near nozzle and tail
                float diamondEnvelope = saturate(sin(along * 3.14159) * 1.2);
                float diamondIntensity = diamondWave * diamondEnvelope * (0.35 * _Throttle + 1.6 * _Afterburner);

                // Base color: outer -> boost blend
                float3 baseCol = lerp(_OuterColor.rgb, _BoostColor.rgb, _Afterburner);
                // Core color: bright concentrated at nozzle, fading axially
                float3 coreCol = _CoreColor.rgb * pow(1.0 - along, 1.8) * (0.5 + 1.0 * _Throttle + 1.2 * _Afterburner);
                // Diamond hotspots
                float3 diamondCol = _CoreColor.rgb * diamondIntensity * 2.5;

                // Combine: base + turbulent core + streaks + diamonds
                float3 finalCol = (baseCol * (0.4 + 0.9 * turbulence) + coreCol + diamondCol) * edgeFade * tipFade;
                // Add bright streak highlights
                finalCol += _CoreColor.rgb * ionStreaks * tipFade * (0.8 + 1.2 * _Afterburner);

                // Alpha: controlled by throttle/boost, tapered fade, turbulence, edge
                float alpha = saturate((0.2 + 0.8 * _Throttle + 0.6 * _Afterburner) * tipFade * edgeFade * (0.5 + 0.8 * turbulence));
                return half4(finalCol, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
