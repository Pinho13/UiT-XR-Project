// Glass that looks out onto a rainy night: an overcast sky lit faintly by the moon, dark mountain ridges,
// a scatter of distant town lights and rain running down the pane.
// The view is drawn from the eye's direction, so it sits infinitely far away and shifts correctly as the
// player moves. A glossy reflection of the room sits on top.
Shader "UiT/Night Window"
{
    Properties
    {
        _SkyTop ("Sky Top", Color) = (0.012, 0.016, 0.026, 1)
        _SkyHorizon ("Sky Horizon", Color) = (0.05, 0.065, 0.09, 1)
        _MoonDirection ("Moon Direction (towards the moon)", Vector) = (-0.6, 0.55, 0.3, 0)
        _MoonGlow ("Moon Glow Colour", Color) = (0.16, 0.2, 0.27, 1)
        _FarRidge ("Far Ridge Colour", Color) = (0.02, 0.026, 0.036, 1)
        _NearRidge ("Near Ridge Colour", Color) = (0.008, 0.01, 0.014, 1)
        _TownLights ("Town Light Colour", Color) = (1.4, 0.95, 0.55, 1)
        _TownDensity ("Town Light Density", Range(0, 1)) = 0.25
        _Rain ("Rain On Glass", Range(0, 1)) = 0.5
        _Tint ("Glass Tint", Color) = (0.75, 0.8, 0.85, 1)
        _Reflection ("Room Reflection", Range(0, 2)) = 0.5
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
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _SkyTop;
                half4 _SkyHorizon;
                float4 _MoonDirection;
                half4 _MoonGlow;
                half4 _FarRidge;
                half4 _NearRidge;
                half4 _TownLights;
                half _TownDensity;
                half _Rain;
                half4 _Tint;
                half _Reflection;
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
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float x)
            {
                float i = floor(x);
                float f = frac(x);
                float a = Hash(float2(i, 1.7));
                float b = Hash(float2(i + 1.0, 1.7));
                return lerp(a, b, f * f * (3.0 - 2.0 * f));
            }

            float Ridge(float azimuth, float scale, float seed)
            {
                float h = 0.0;
                float amp = 0.5;
                float freq = scale;
                for (int i = 0; i < 4; i++)
                {
                    h += Noise(azimuth * freq + seed) * amp;
                    freq *= 2.1;
                    amp *= 0.5;
                }
                return h;
            }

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
                output.fogFactor = ComputeFogFactor(positions.positionCS.z);
                return output;
            }

            half3 Outside(float3 dir)
            {
                float elevation = asin(clamp(dir.y, -1.0, 1.0));
                float azimuth = atan2(dir.x, dir.z) / PI * 6.0 + 6.0; // 0..12 around the horizon

                // Overcast sky, brighter low down and around the hidden moon.
                half3 sky = lerp(_SkyHorizon.rgb, _SkyTop.rgb, saturate(elevation / 0.6));
                float moon = saturate(dot(dir, normalize(_MoonDirection.xyz)));
                sky += _MoonGlow.rgb * (pow(moon, 6.0) * 0.8 + pow(moon, 40.0) * 0.6);
                // Slow-moving cloud banks.
                float cloud = Noise(azimuth * 3.0 + _Time.y * 0.02) * Noise(elevation * 9.0 + azimuth * 1.3 + 3.0);
                sky *= 0.8 + cloud * 0.5;

                // Two mountain ridges.
                float far = 0.05 + Ridge(azimuth, 1.3, 2.0) * 0.12;
                float near = 0.015 + Ridge(azimuth, 2.2, 7.0) * 0.07;
                half3 color = sky;
                color = lerp(color, _FarRidge.rgb + sky * 0.15, step(elevation, far));
                color = lerp(color, _NearRidge.rgb, step(elevation, near));

                // Town lights scattered along the foot of the near ridge.
                float2 cell = float2(azimuth * 90.0, elevation * 260.0);
                float2 id = floor(cell);
                float2 f = frac(cell) - 0.5;
                float lit = step(1.0 - _TownDensity * 0.35, Hash(id)) * step(elevation, near - 0.004) * step(-0.05, elevation);
                float dot_ = saturate(1.0 - length(f) * 3.0);
                float twinkle = 0.75 + 0.25 * sin(_Time.y * (1.0 + Hash(id + 3.0) * 2.0) + Hash(id) * 6.28);
                color += _TownLights.rgb * lit * dot_ * dot_ * twinkle * lerp(0.4, 1.0, Hash(id + 7.0));

                // Below the horizon: wet ground catching a little sky.
                color = lerp(color, _NearRidge.rgb + sky * 0.1, step(elevation, -0.05));
                return color;
            }

            // Rain running down the pane, in world-space metres on the glass.
            half RainOnGlass(float3 positionWS, half3 normal)
            {
                float3 side = normalize(cross(float3(0, 1, 0), normal) + 1e-4);
                float u = dot(positionWS, side);
                float v = positionWS.y;

                float column = floor(u * 55.0);
                float speed = 0.35 + Hash(float2(column, 2.0)) * 0.6;
                float offset = Hash(float2(column, 5.0)) * 10.0;
                float t = frac((v + _Time.y * speed + offset) * 0.9);
                float streak = smoothstep(0.0, 0.03, t) * (1.0 - smoothstep(0.03, 0.4, t));
                float width = saturate(1.0 - abs(frac(u * 55.0) - 0.5) * 6.0);
                float present = step(0.55, Hash(float2(column, floor(_Time.y * 0.15 + offset))));

                // Small static beads between the streaks.
                float2 bead = float2(u, v) * 140.0;
                float beadDot = saturate(1.0 - length(frac(bead) - 0.5) * 4.0) * step(0.93, Hash(floor(bead)));

                return (streak * width * present + beadDot * 0.6) * _Rain;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half3 normal = normalize(input.normalWS);
                float3 toPixel = normalize(input.positionWS - GetCameraPositionWS());
                half3 viewDir = -toPixel;

                half3 color = Outside(toPixel) * _Tint.rgb;

                // Rain picks up the light from outside and the room.
                half rain = RainOnGlass(input.positionWS, normal);
                color += rain * (_SkyHorizon.rgb * 1.5 + SampleSH(normal) * 0.4);

                // The room reflected in the glass, stronger at grazing angles.
                half fresnel = pow(1.0h - saturate(abs(dot(normal, viewDir))), 4.0h);
                color += SampleSH(reflect(toPixel, normal)) * (0.05h + fresnel * 0.5h) * _Reflection;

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
