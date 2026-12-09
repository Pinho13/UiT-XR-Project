// Soft glowing outline drawn around things the player is looking for, when the flashlight finds them.
// It is an inverted hull: the mesh is pushed out along smoothed normals and only its back faces are drawn,
// so a rim shows around the object's silhouette. Hidden behind walls like any other surface.
Shader "UiT/Find Outline"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.72, 0.32, 1)
        _Width ("Width (m at 1 m away)", Float) = 0.006
        _Fade ("Fade", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha One

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Width;
                half _Fade;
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
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = normalize(TransformObjectToWorldNormal(input.normalOS));
                // Wider further away, so the rim stays visible across a room.
                float distance = length(_WorldSpaceCameraPos - positionWS);
                positionWS += normalWS * _Width * clamp(distance, 0.6, 5.0) * saturate(_Fade * 4.0);
                output.positionCS = TransformWorldToHClip(positionWS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half pulse = 0.8 + 0.2 * sin(_Time.y * 4.0);
                return half4(_Color.rgb * 1.4, _Color.a * _Fade * pulse);
            }
            ENDHLSL
        }
    }
}
