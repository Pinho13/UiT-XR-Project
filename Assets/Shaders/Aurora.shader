// Northern lights: soft curtains of light that drift and ripple. Drawn on long ribbon meshes high in the sky.
// UV x runs along the ribbon, UV y from its bottom edge (0) to the top (1). Additive, not fogged.
Shader "UiT/Aurora"
{
    Properties
    {
        _Low ("Lower colour", Color) = (0.2, 1, 0.55, 1)
        _High ("Upper colour", Color) = (0.55, 0.25, 0.9, 1)
        _Intensity ("Intensity", Range(0, 3)) = 1
        _Speed ("Drift speed", Float) = 0.05
        _Seed ("Seed", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Aurora"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            Blend One One

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Low;
                half4 _High;
                half _Intensity;
                float _Speed;
                float _Seed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            float Hash(float n) { return frac(sin(n) * 43758.5453); }

            float Noise(float x)
            {
                float i = floor(x);
                float f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(Hash(i + _Seed * 17.0), Hash(i + 1.0 + _Seed * 17.0), f);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float t = _Time.y * _Speed;
                float x = input.uv.x;
                float y = input.uv.y;
                // Vertical rays: fine streaks of noise along the ribbon, slowly sliding sideways.
                float rays = Noise(x * 90.0 + t * 20.0) * 0.6 + Noise(x * 23.0 - t * 9.0) * 0.4;
                rays = pow(rays, 1.6);
                // Brightness breathing along the curtain.
                float bands = 0.45 + 0.55 * Noise(x * 6.0 + t * 4.0 + 3.0);
                // Sharp lower edge, long soft fade upward, and faded ends.
                float lower = smoothstep(0.0, 0.08, y);
                float upper = pow(saturate(1.0 - y), 1.8);
                float ends = smoothstep(0.0, 0.12, x) * smoothstep(1.0, 0.88, x);
                float a = rays * bands * lower * upper * ends;
                half3 colour = lerp(_Low.rgb, _High.rgb, smoothstep(0.25, 0.95, y));
                return half4(colour * a * _Intensity, 1);
            }
            ENDHLSL
        }
    }
}
