Shader "Custom/SC_EnergyShield"
{
    Properties
    {
        [HDR] _BaseColor ("Base Color", Color) = (0.1, 0.55, 1.0, 0.12)
        [HDR] _ShieldColor ("Shield Color", Color) = (0.1, 0.75, 1.0, 1.0)
        [HDR] _RimColor ("Rim Color", Color) = (0.35, 0.9, 1.5, 1.0)
        [HDR] _HitColor ("Hit Color", Color) = (0.4, 1.6, 2.2, 1.0)
        [HDR] _BreakColor ("Break Color", Color) = (2.0, 0.25, 0.15, 1.0)

        _Opacity ("Idle Opacity", Range(0, 1)) = 0.0
        _RimPower ("Fresnel Rim Power", Range(0.5, 10)) = 3.5
        _FresnelPower ("Fresnel Power", Range(0.5, 10)) = 3.5
        _IntersectWidth ("Intersection Depth Fade", Range(0.05, 5)) = 0.8
        _HexTexture ("Hex Pattern Texture", 2D) = "white" {}
        _NoiseTexture ("Distortion Noise Texture", 2D) = "gray" {}
        _HexScale ("Hex Tiling Scale", Range(0.1, 30)) = 6.0
        _ScrollSpeed ("Pattern Scroll Speed", Float) = 0.18
        _HitDuration ("Hit Ripple Duration", Range(0.1, 5)) = 0.85
        _BreakDuration ("Break Duration", Range(0.1, 5)) = 1.5
        _BreakAmount ("Break Amount", Range(0, 1)) = 0.0
        _RechargeProgress ("Recharge Progress", Range(0, 1)) = 0.0
        _HealthRatio ("Shield Health Ratio", Range(0, 1)) = 1.0
        _HitCount ("Active Hit Count", Int) = 0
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
            Name "SC_EnergyShieldPass"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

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
                float3 positionOS  : TEXCOORD0;
                float3 normalOS    : TEXCOORD1;
                float3 worldPos    : TEXCOORD2;
                float3 worldNormal : TEXCOORD3;
                float4 screenPos   : TEXCOORD4;
                float2 uv          : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_HexTexture);
            SAMPLER(sampler_HexTexture);
            TEXTURE2D(_NoiseTexture);
            SAMPLER(sampler_NoiseTexture);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _ShieldColor;
                half4 _RimColor;
                half4 _HitColor;
                half4 _BreakColor;
                float4 _HexTexture_ST;
                float4 _NoiseTexture_ST;
                float _Opacity;
                float _RimPower;
                float _FresnelPower;
                float _IntersectWidth;
                float _HexScale;
                float _ScrollSpeed;
                float _HitDuration;
                float _BreakDuration;
                float _BreakAmount;
                float _RechargeProgress;
                float _HealthRatio;
                float _HitCount;
            CBUFFER_END

            // Updated via MaterialPropertyBlock (outside UnityPerMaterial)
            float4 _HitPositions[8];
            float _HitTimes[8];
            float4 _HitColors[8];
            float _HitRadii[8];

            float SampleTriplanarHex(float3 posOS, float3 normalOS, float scale, float scroll)
            {
                float3 blend = abs(normalOS);
                blend = pow(blend, 4.0);
                blend /= max(dot(blend, 1.0), 0.0001);

                float2 uvX = posOS.zy * scale + float2(0.0, scroll);
                float2 uvY = posOS.xz * scale + float2(scroll, 0.0);
                float2 uvZ = posOS.xy * scale + float2(0.0, -scroll);

                float hx = SAMPLE_TEXTURE2D(_HexTexture, sampler_HexTexture, uvX).r;
                float hy = SAMPLE_TEXTURE2D(_HexTexture, sampler_HexTexture, uvY).r;
                float hz = SAMPLE_TEXTURE2D(_HexTexture, sampler_HexTexture, uvZ).r;
                return hx * blend.x + hy * blend.y + hz * blend.z;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionOS = IN.positionOS.xyz;
                OUT.normalOS = normalize(IN.normalOS);
                OUT.worldPos = posInputs.positionWS;
                OUT.worldNormal = normalize(normInputs.normalWS);
                OUT.screenPos = ComputeScreenPos(posInputs.positionCS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float3 viewDirWS = normalize(GetWorldSpaceViewDir(IN.worldPos));
                float3 normalWS = normalize(IN.worldNormal) * (facing > 0 ? 1.0 : -1.0);

                // Fresnel edge glow
                float rimPower = max(0.5, min(_RimPower, _FresnelPower));
                float ndotv = saturate(abs(dot(normalWS, viewDirWS)));
                float fresnel = pow(1.0 - ndotv, rimPower);

                // Triplanar hex grid + noise flow
                float scroll = _Time.y * _ScrollSpeed;
                float hex = SampleTriplanarHex(IN.positionOS, IN.normalOS, _HexScale * 0.25, scroll * 0.2);
                float hexLines = smoothstep(0.35, 0.85, hex);
                float noise = SAMPLE_TEXTURE2D(_NoiseTexture, sampler_NoiseTexture, IN.uv * 2.0 + float2(scroll, -scroll * 0.7)).r;

                // Scene depth intersection highlight (where shield meets hull/asteroids)
                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 0.0001);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEyeZ = LinearEyeDepth(rawDepth, _ZBufferParams);
                float fragEyeZ = IN.screenPos.w;
                float depthDiff = max(0.0, sceneEyeZ - fragEyeZ);
                float intersection = pow(1.0 - saturate(depthDiff / max(0.01, _IntersectWidth)), 2.5);

                // Multi-hit localized ripples (up to 8 simultaneous impacts)
                float totalRipple = 0.0;
                float totalCore = 0.0;
                float3 rippleColorAccum = float3(0.0, 0.0, 0.0);

                [unroll]
                for (int i = 0; i < 8; i++)
                {
                    float hitAge = _Time.y - _HitTimes[i];
                    if (_HitTimes[i] > 0.0001 && hitAge >= 0.0 && hitAge < _HitDuration)
                    {
                        float normAge = saturate(hitAge / max(0.01, _HitDuration));
                        float fade = (1.0 - normAge) * (1.0 - normAge);
                        float maxR = max(0.2, _HitRadii[i]);
                        float currentR = lerp(0.05, maxR, pow(normAge, 0.65));

                        float dist = distance(IN.positionOS, _HitPositions[i].xyz);
                        float ringWidth = max(0.08, maxR * 0.22);
                        float ring = exp(-pow((dist - currentR) / ringWidth, 2.0));
                        float impactFlash = exp(-dist / (maxR * 0.25)) * pow(1.0 - normAge, 3.0);

                        float intensity = (ring * (0.65 + 0.85 * hexLines) + impactFlash * 1.4) * fade;
                        totalRipple += intensity;
                        totalCore += impactFlash;
                        rippleColorAccum += _HitColors[i].rgb * intensity;
                    }
                }

                // Low-shield instability flicker (<25% HP)
                float lowShield = saturate((0.25 - _HealthRatio) * 4.0);
                float flicker = 1.0 - lowShield * 0.45 * step(0.65, frac(sin(_Time.y * 23.0 + noise * 12.0) * 43758.5));

                // Shield break dissolve + electrical shatter
                float breakDissolve = 1.0;
                float3 breakEdgeCol = 0.0;
                if (_BreakAmount > 0.001)
                {
                    float threshold = _BreakAmount * 1.05;
                    float edge = smoothstep(threshold - 0.12, threshold, noise);
                    breakDissolve = edge;
                    float breakRim = smoothstep(threshold - 0.15, threshold, noise) * (1.0 - smoothstep(threshold, threshold + 0.12, noise));
                    breakEdgeCol = _BreakColor.rgb * breakRim * 3.0;
                }

                // Shield recharge sweep wave (bottom to top in object space)
                float3 rechargeCol = 0.0;
                if (_RechargeProgress > 0.001 && _RechargeProgress < 0.999)
                {
                    float sweepY = lerp(-0.6, 0.6, _RechargeProgress);
                    float band = exp(-pow((IN.positionOS.y - sweepY) / 0.09, 2.0));
                    rechargeCol = _RimColor.rgb * band * (1.0 + hexLines) * 2.0;
                }

                // Compose final HDR color & alpha (invisible when idle, visible on hit/recharge/break; attenuated inside cockpit)
                float effectActive = saturate(totalRipple * 1.4 + totalCore * 2.0 + step(0.001, _BreakAmount) + step(0.001, _RechargeProgress) * step(_RechargeProgress, 0.999));
                float idleMask = saturate(fresnel * 0.85 + intersection * 0.9) * _Opacity;
                float hitIntersect = intersection * 0.45 * saturate(effectActive + _Opacity);
                float3 baseRGB = lerp(_BaseColor.rgb, _RimColor.rgb, fresnel) * (0.45 + 0.75 * hexLines);
                float3 hitRGB = rippleColorAccum + _HitColor.rgb * totalCore;

                float backfaceScale = facing > 0 ? 1.0 : 0.22;
                float3 finalRGB = (baseRGB * (idleMask + totalRipple * 0.4) + hitRGB + rechargeCol + breakEdgeCol) * flicker * backfaceScale;
                float finalAlpha = saturate(idleMask + totalRipple * 0.95 + totalCore + hitIntersect) * breakDissolve * flicker * backfaceScale;

                // Keep completely clean when broken
                finalAlpha *= saturate(1.0 - _BreakAmount * 0.95 + length(breakEdgeCol));

                return half4(finalRGB, saturate(finalAlpha));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
