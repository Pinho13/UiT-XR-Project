// A soft shaft of light through dusty air, drawn as an additive volume.
// The mesh carries the shape: uv.x runs across a side (0-1) and uv.y along the shaft from the opening (0)
// to its far end (1). Edges, the far end and faces seen side-on fade out, and the shaft fades away when the
// viewer walks into it, so it never becomes a flat sheet in VR.
Shader "UiT/Light Shaft"
{
    Properties
    {
        _Color ("Colour", Color) = (0.35, 0.45, 0.6, 1)
        _Intensity ("Intensity", Range(0, 1)) = 0.08
        _LengthFalloff ("Length Falloff", Range(0.5, 6)) = 1.6
        _NoiseScale ("Dust Noise Scale", Float) = 1.5
        _NoiseSpeed ("Dust Noise Speed", Float) = 0.03
        _NearFade ("Near Fade (start, end)", Vector) = (0.3, 1.4, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity;
                half _LengthFalloff;
                float _NoiseScale;
                float _NoiseSpeed;
                float4 _NearFade;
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
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Noise(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x),
                                 lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x),
                                 lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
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
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 toCamera = GetCameraPositionWS() - input.positionWS;
                half3 viewDir = normalize(toCamera);
                half3 normal = normalize(input.normalWS);

                half across = sin(saturate(input.uv.x) * PI);
                half along = pow(saturate(1.0h - input.uv.y), _LengthFalloff) * smoothstep(0.0h, 0.08h, input.uv.y);
                half facing = pow(abs(dot(normal, viewDir)), 1.5h);
                half near = smoothstep(_NearFade.x, _NearFade.y, length(toCamera));

                float3 p = input.positionWS * _NoiseScale + float3(0.0, -_Time.y * _NoiseSpeed, _Time.y * _NoiseSpeed * 0.5);
                half dust = 0.65h + 0.7h * Noise(p) * Noise(p * 2.3 + 4.0);

                half amount = across * along * facing * near * dust * _Intensity;
                return half4(_Color.rgb * amount, 0);
            }
            ENDHLSL
        }
    }
}
