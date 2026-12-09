// A computer screen: a lit glass panel with the picture behind it.
// - Off: dark glossy glass that reflects the room's light and the flashlight.
// - On: the picture glows through a fine pixel grid, with a soft backlight falloff at the edges, a faint
//   slow refresh band and a slight flicker. The glass reflections stay on top, so it reads as a real panel.
// - _Power (0-1) drives the switch-on: a bright line opens up into the picture, then the backlight settles.
// The picture is mapped from object space through _ScreenRect, so meshes without UVs work.
Shader "UiT/Monitor Screen"
{
    Properties
    {
        [MainTexture] _BaseMap ("Picture", 2D) = "black" {}
        _Brightness ("Brightness", Range(0, 4)) = 1.2
        _Power ("Power", Range(0, 1)) = 1
        _ScreenRect ("Screen Rect (object x, y, width, height)", Vector) = (-0.26, 0.235, 0.52, 0.3)
        _PixelGrid ("Pixel Grid (columns, rows)", Vector) = (480, 270, 0, 0)
        _GridStrength ("Pixel Grid Strength", Range(0, 1)) = 0.35
        _EdgeFalloff ("Backlight Edge Falloff", Range(0, 1)) = 0.35
        _BandStrength ("Refresh Band Strength", Range(0, 0.2)) = 0.035
        _Flicker ("Flicker", Range(0, 0.2)) = 0.025
        _GlassColor ("Glass Colour", Color) = (0.018, 0.022, 0.028, 1)
        _Reflection ("Glass Reflection", Range(0, 2)) = 0.6
        _Gloss ("Glass Gloss", Range(0.01, 1)) = 0.85
        _GlareStrength ("Static Glare", Range(0, 0.2)) = 0.03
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

            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half _Brightness;
                half _Power;
                float4 _ScreenRect;
                float4 _PixelGrid;
                half _GridStrength;
                half _EdgeFalloff;
                half _BandStrength;
                half _Flicker;
                half4 _GlassColor;
                half _Reflection;
                half _Gloss;
                half _GlareStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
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
                output.uv = (input.positionOS.xy - _ScreenRect.xy) / _ScreenRect.zw;
                output.fogFactor = ComputeFogFactor(positions.positionCS.z);
                return output;
            }

            // Glossy highlight of one light on the glass.
            half3 Glint(Light light, half3 normal, half3 viewDir)
            {
                half3 halfDir = SafeNormalize(light.direction + viewDir);
                half spec = pow(saturate(dot(normal, halfDir)), exp2(_Gloss * 11.0h));
                return light.color * light.distanceAttenuation * spec * saturate(dot(normal, light.direction) + 0.1h);
            }

            half3 Picture(float2 uv)
            {
                half power = saturate(_Power);
                // Switch-on: a thin bright line opens vertically into the picture.
                half open = saturate((power - 0.15h) / 0.55h);
                half halfHeight = lerp(0.004h, 0.5h, open * open);
                half reveal = 1.0h - smoothstep(halfHeight, halfHeight + 0.01h, abs(uv.y - 0.5h));
                half flash = saturate(1.0h - open) * step(0.02h, power) * 3.0h;
                half settle = smoothstep(0.7h, 1.0h, power);

                half3 col = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv * _BaseMap_ST.xy + _BaseMap_ST.zw).rgb;
                col = lerp(half3(0.75h, 0.85h, 1.0h) * flash, col * (0.6h + 0.4h * settle), saturate(open * 1.5h));

                // Pixel grid: faint dark lines between pixels, faded out where they would alias.
                float2 cell = uv * _PixelGrid.xy;
                float2 width = fwidth(cell);
                half2 line_ = smoothstep(0.5h - width, 0.5h, abs(frac(cell) - 0.5h));
                half fade = saturate(1.0h - max(width.x, width.y) * 2.0h);
                col *= 1.0h - _GridStrength * fade * max(line_.x, line_.y);

                // Backlight: slightly darker towards the edges and corners.
                float2 centered = uv * 2.0h - 1.0h;
                half edge = 1.0h - _EdgeFalloff * dot(centered * centered, half2(0.35h, 0.55h));
                col *= edge;

                // A slow refresh band and a slight flicker.
                half band = exp(-pow((frac(uv.y - _Time.y * 0.11h) - 0.5h) * 9.0h, 2.0h));
                half flicker = 1.0h - _Flicker * (0.5h + 0.5h * sin(_Time.y * 61.0h) * sin(_Time.y * 7.3h));
                col *= (1.0h + band * _BandStrength) * flicker;

                return col * reveal * _Brightness * step(0.001h, power);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.uv;
                half3 normal = normalize(input.normalWS);
                half3 viewDir = SafeNormalize(GetWorldSpaceViewDir(input.positionWS));
                half inside = step(0.0h, uv.x) * step(uv.x, 1.0h) * step(0.0h, uv.y) * step(uv.y, 1.0h);

                // Glass: dark base, the room's ambient reflected more at grazing angles, and light glints.
                half fresnel = pow(1.0h - saturate(dot(normal, viewDir)), 4.0h);
                half3 reflected = SampleSH(reflect(-viewDir, normal));
                half3 color = _GlassColor.rgb + reflected * (0.08h + fresnel * 0.6h) * _Reflection;

                half3 glints = Glint(GetMainLight(), normal, viewDir);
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
                    glints += Glint(light, normal, viewDir);
                }
                #endif

                LIGHT_LOOP_BEGIN(lightCount)
                    Light light = GetAdditionalLight(lightIndex, input.positionWS, shadowMask);
                    glints += Glint(light, normal, viewDir);
                LIGHT_LOOP_END
                #endif
                color += glints * 0.5h * _Reflection;

                // A faint diagonal glare streak, as if from a window behind the viewer.
                half streak = exp(-pow((uv.x + uv.y * 0.6h - 0.95h) * 7.0h, 2.0h));
                // It only shows as much as the room is lit, so dark screens stay dark.
                half roomLight = saturate(Luminance(reflected) * 6.0h + Luminance(glints) * 2.0h);
                color += streak * _GlareStrength * inside * roomLight;

                color += Picture(uv) * inside;
                color = MixFog(color, input.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }

    FallBack "Universal Render Pipeline/Unlit"
}
