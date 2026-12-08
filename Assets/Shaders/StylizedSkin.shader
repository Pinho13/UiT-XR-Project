// Soft, rounded shading for the player's hands and sleeves.
// - Wrapped diffuse with a warm tint where light fades into shadow, so skin reads as soft rather than flat plastic.
// - A rim that picks up the surrounding light, so the silhouette separates from dark rooms.
// - A broad, faint highlight.
// It lights from the main light, every additional light (the flashlight) and the light probes.
Shader "UiT/Stylized Skin"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        _ScatterColor ("Scatter Colour", Color) = (0.85, 0.35, 0.25, 1)
        _Wrap ("Light Wrap", Range(0, 1)) = 0.5
        _SpecColor ("Highlight Colour", Color) = (1, 0.95, 0.9, 1)
        _SpecStrength ("Highlight Strength", Range(0, 1)) = 0.18
        _Gloss ("Highlight Tightness", Range(0.01, 1)) = 0.25
        _RimColor ("Rim Colour", Color) = (1, 0.85, 0.7, 1)
        _RimStrength ("Rim Strength", Range(0, 2)) = 0.6
        _RimPower ("Rim Width", Range(0.5, 8)) = 3
        _AmbientBoost ("Ambient Boost", Range(0, 3)) = 1.3
        _MinAmbient ("Minimum Ambient", Color) = (0.035, 0.04, 0.05, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _ScatterColor;
                half _Wrap;
                half4 _SpecColor;
                half _SpecStrength;
                half _Gloss;
                half4 _RimColor;
                half _RimStrength;
                half _RimPower;
                half _AmbientBoost;
                half4 _MinAmbient;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positions.positionCS;
                output.positionWS = positions.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(positions.positionCS.z);
                return output;
            }

            // Diffuse and highlight from one light.
            half3 Shade(Light light, half3 normal, half3 viewDir, half3 albedo, out half3 rimLight)
            {
                half3 radiance = light.color * (light.distanceAttenuation * light.shadowAttenuation);
                half ndotl = dot(normal, light.direction);

                // Wrapped diffuse: light bends a little past the terminator, tinted warm like light through skin.
                half wrapped = saturate((ndotl + _Wrap) / (1.0h + _Wrap));
                half3 scatter = lerp(_ScatterColor.rgb, half3(1, 1, 1), saturate(ndotl * 2.0h));
                half3 diffuse = albedo * wrapped * scatter;

                half3 halfDir = SafeNormalize(light.direction + viewDir);
                half spec = pow(saturate(dot(normal, halfDir)), exp2(_Gloss * 10.0h)) * _SpecStrength * saturate(ndotl + 0.2h);

                rimLight = radiance * wrapped;
                return radiance * (diffuse + _SpecColor.rgb * spec);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 albedo = tex.rgb * _BaseColor.rgb;
                half3 normal = normalize(input.normalWS);
                half3 viewDir = SafeNormalize(GetWorldSpaceViewDir(input.positionWS));

                // Ambient from the probes, plus a floor so the hands never vanish completely.
                half3 ambient = SampleSH(normal) * _AmbientBoost + _MinAmbient.rgb;
                half3 color = albedo * ambient;
                half3 rimSource = ambient;
                half3 rimLight;

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                color += Shade(mainLight, normal, viewDir, albedo, rimLight);
                rimSource += rimLight;

                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = normal;
                inputData.viewDirectionWS = viewDir;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                half4 shadowMask = half4(1, 1, 1, 1);
                uint lightCount = GetAdditionalLightsCount();

                #if USE_CLUSTER_LIGHT_LOOP
                UNITY_LOOP for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                {
                    Light light = GetAdditionalLight(lightIndex, input.positionWS, shadowMask);
                    color += Shade(light, normal, viewDir, albedo, rimLight);
                    rimSource += rimLight;
                }
                #endif

                LIGHT_LOOP_BEGIN(lightCount)
                    Light light = GetAdditionalLight(lightIndex, input.positionWS, shadowMask);
                    color += Shade(light, normal, viewDir, albedo, rimLight);
                    rimSource += rimLight;
                LIGHT_LOOP_END
                #endif

                // Rim: brightest at grazing angles, scaled by how much light is around so it never glows in the dark.
                half fresnel = pow(1.0h - saturate(dot(normal, viewDir)), _RimPower);
                color += fresnel * _RimStrength * _RimColor.rgb * rimSource * albedo;

                color = MixFog(color, input.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }

    FallBack "Universal Render Pipeline/Lit"
}
