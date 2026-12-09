Shader "Custom/PlanetAtmosphere"
{
    Properties
    {
        _MainTex ("Surface Albedo", 2D) = "white" {}
        _NightMap ("City Lights / Night Emission", 2D) = "black" {}
        _CloudMap ("Cloud Layer (R)", 2D) = "black" {}
        [HDR] _AtmoColor ("Atmosphere Rim Color", Color) = (0.28, 0.68, 1.45, 1)
        [HDR] _SunsetColor ("Terminator Scatter Color", Color) = (1.35, 0.45, 0.14, 1)
        [HDR] _NightColor ("Night Lights Tint", Color) = (1.8, 1.25, 0.65, 1)
        _NightIntensity ("Night Lights Intensity", Range(0, 4)) = 1.25
        _CloudOpacity ("Cloud Opacity", Range(0, 1)) = 0.65
        _CloudSpeed ("Cloud Scroll Speed", Float) = 0.004
        _AtmoPower ("Atmosphere Fresnel Power", Range(1, 8)) = 3.2
        _AtmoIntensity ("Atmosphere Intensity", Range(0, 3)) = 1.15
        _AmbientFloor ("Space Ambient Floor", Range(0, 0.25)) = 0.02
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "PlanetSurfacePass"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On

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

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_NightMap);
            SAMPLER(sampler_NightMap);
            TEXTURE2D(_CloudMap);
            SAMPLER(sampler_CloudMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _AtmoColor;
                half4 _SunsetColor;
                half4 _NightColor;
                float _NightIntensity;
                float _CloudOpacity;
                float _CloudSpeed;
                float _AtmoPower;
                float _AtmoIntensity;
                float _AmbientFloor;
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
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float3 N = normalize(input.worldNormal);
                float3 V = normalize(GetWorldSpaceViewDir(input.worldPos));

                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float ndotl = dot(N, L);

                // Wrapped terminator for atmospheric twilight band
                float diffuse = saturate((ndotl + 0.12) / 1.12);
                float dayMask = smoothstep(-0.18, 0.28, ndotl);
                float twilightBand = saturate(1.0 - abs(ndotl) * 5.0) * saturate(ndotl + 0.35);

                half3 albedo = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).rgb;

                float2 cloudUV = float2(frac(input.uv.x + _Time.y * _CloudSpeed), input.uv.y);
                half clouds = SAMPLE_TEXTURE2D(_CloudMap, sampler_CloudMap, cloudUV).r * _CloudOpacity;
                albedo = lerp(albedo, half3(0.96, 0.98, 1.0), clouds);

                // Night city lights on unlit hemisphere
                half3 nightSample = SAMPLE_TEXTURE2D(_NightMap, sampler_NightMap, input.uv).rgb;
                float nightMask = smoothstep(0.08, -0.25, ndotl) * (1.0 - clouds * 0.75);
                half3 nightGlow = nightSample * _NightColor.rgb * _NightIntensity * nightMask;

                // Atmospheric Rayleigh Fresnel rim weighted by sunlit hemisphere
                float fresnel = pow(saturate(1.0 - saturate(dot(N, V))), _AtmoPower);
                half3 atmoScatter = (_AtmoColor.rgb * (dayMask * 0.85 + 0.08) + _SunsetColor.rgb * twilightBand * 0.65)
                                  * fresnel * _AtmoIntensity;

                half3 litColor = albedo * (mainLight.color * diffuse + _AmbientFloor)
                               + _SunsetColor.rgb * twilightBand * 0.12 * mainLight.color
                               + nightGlow
                               + atmoScatter;

                return half4(litColor, 1.0);
            }
            ENDHLSL
        }
    }
}
