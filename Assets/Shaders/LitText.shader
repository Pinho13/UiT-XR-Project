// TextMesh Pro text that is lit like paint on a surface, instead of glowing at a fixed colour.
// Used for writing on boards and walls: it darkens with the room and shows up in the flashlight.
// The glyph shape comes from the font atlas's signed distance field; edges are anti-aliased per pixel.
Shader "UiT/Lit Text"
{
    Properties
    {
        _MainTex ("Font Atlas", 2D) = "white" {}
        _FaceColor ("Face Colour", Color) = (1, 1, 1, 1)
        _Softness ("Edge Softness", Range(0.5, 4)) = 1.2
        _Dilate ("Dilate", Range(-0.2, 0.2)) = 0
        _Gloss ("Ink Sheen", Range(0, 1)) = 0.15
        _AmbientBoost ("Ambient Boost", Range(0, 3)) = 1

        // Read by TextMesh Pro when it builds the text mesh.
        _GradientScale ("Gradient Scale", Float) = 5
        _ScaleRatioA ("Scale Ratio A", Float) = 1
        _WeightNormal ("Weight Normal", Float) = 0
        _WeightBold ("Weight Bold", Float) = 0.5
        _TextureWidth ("Texture Width", Float) = 512
        _TextureHeight ("Texture Height", Float) = 512
        _FaceDilate ("Face Dilate", Range(-1, 1)) = 0
        _OutlineWidth ("Outline Width", Range(0, 1)) = 0
        _OutlineSoftness ("Outline Softness", Range(0, 1)) = 0
        _UnderlayOffsetX ("Underlay Offset X", Range(-1, 1)) = 0
        _UnderlayOffsetY ("Underlay Offset Y", Range(-1, 1)) = 0
        _UnderlayDilate ("Underlay Dilate", Range(-1, 1)) = 0
        _UnderlaySoftness ("Underlay Softness", Range(0, 1)) = 0
        _ScaleRatioB ("Scale Ratio B", Float) = 1
        _ScaleRatioC ("Scale Ratio C", Float) = 1
        _VertexOffsetX ("Vertex Offset X", Float) = 0
        _VertexOffsetY ("Vertex Offset Y", Float) = 0
        _ClipRect ("Clip Rect", Vector) = (-32767, -32767, 32767, 32767)
        _MaskSoftnessX ("Mask Softness X", Float) = 0
        _MaskSoftnessY ("Mask Softness Y", Float) = 0
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _FaceColor;
                half _Softness;
                half _Dilate;
                half _Gloss;
                half _AmbientBoost;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 color : COLOR;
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
                // Text meshes face -Z; light the side the reader sees.
                output.normalWS = TransformObjectToWorldNormal(float3(0, 0, -1));
                output.uv = input.uv;
                // TextMesh Pro already writes linear vertex colours in a linear project.
                output.color = input.color * _FaceColor;
                output.fogFactor = ComputeFogFactor(positions.positionCS.z);
                return output;
            }

            half3 Diffuse(Light light, half3 normal, half3 viewDir, out half3 sheen)
            {
                half3 radiance = light.color * (light.distanceAttenuation * light.shadowAttenuation);
                half ndotl = saturate(dot(normal, light.direction));
                half3 halfDir = SafeNormalize(light.direction + viewDir);
                sheen = radiance * pow(saturate(dot(normal, halfDir)), 48.0h) * ndotl;
                return radiance * ndotl;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // Glyph coverage from the distance field.
                half distance = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a + _Dilate;
                half width = max(fwidth(distance) * _Softness, 1e-4h);
                half coverage = smoothstep(0.5h - width, 0.5h + width, distance);
                clip(coverage * input.color.a - 0.002h);

                half3 normal = normalize(input.normalWS);
                half3 viewDir = SafeNormalize(GetWorldSpaceViewDir(input.positionWS));
                half3 light = SampleSH(normal) * _AmbientBoost;
                half3 sheen = 0;
                half3 s;

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                light += Diffuse(GetMainLight(shadowCoord), normal, viewDir, s);
                sheen += s;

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
                    Light l = GetAdditionalLight(lightIndex, input.positionWS, shadowMask);
                    light += Diffuse(l, normal, viewDir, s);
                    sheen += s;
                }
                #endif

                LIGHT_LOOP_BEGIN(lightCount)
                    Light l = GetAdditionalLight(lightIndex, input.positionWS, shadowMask);
                    light += Diffuse(l, normal, viewDir, s);
                    sheen += s;
                LIGHT_LOOP_END
                #endif

                half3 color = input.color.rgb * light + sheen * _Gloss;
                color = MixFog(color, input.fogFactor);
                half alpha = coverage * input.color.a;
                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }

    FallBack "TextMeshPro/Distance Field"
}
