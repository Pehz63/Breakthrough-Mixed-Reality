// TextMeshPro distance field text (face only) that real objects can hide. See BreakthroughOcclusion.hlsl.
// The property names are the ones TextMeshPro sets and reads on a font material.
Shader "Breakthrough/Text Occluded"
{
    Properties
    {
        _MainTex ("Font Atlas", 2D) = "white" {}
        _FaceColor ("Face Color", Color) = (1, 1, 1, 1)
        _FaceDilate ("Face Dilate", Range(-1, 1)) = 0
        _OutlineWidth ("Outline Width (unused, read by TextMeshPro)", Float) = 0
        _OutlineSoftness ("Outline Softness (unused, read by TextMeshPro)", Float) = 0
        _WeightNormal ("Weight Normal", Float) = 0
        _WeightBold ("Weight Bold", Float) = 0.5
        _ScaleRatioA ("Scale Ratio A", Float) = 1
        _GradientScale ("Gradient Scale", Float) = 5
        _TextureWidth ("Texture Width", Float) = 512
        _TextureHeight ("Texture Height", Float) = 512
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ HARD_OCCLUSION SOFT_OCCLUSION

            #include "BreakthroughOcclusion.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _FaceColor;
                float _FaceDilate;
                float _WeightNormal;
                float _WeightBold;
                float _ScaleRatioA;
                float _GradientScale;
                float _TextureWidth;
                float _TextureHeight;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0; // w is negative for bold characters
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.color = input.color * _FaceColor;
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float distance = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv.xy).a;
                float weight = lerp(_WeightNormal, _WeightBold, step(input.uv.w, 0)) / 4.0;
                weight = (weight + _FaceDilate) * _ScaleRatioA * 0.5;
                // The edge is smoothed over one screen pixel.
                float coverage = saturate((distance - (0.5 - weight)) / max(fwidth(distance), 0.0001) + 0.5);

                float alpha = input.color.a * coverage * BreakthroughVisibility(input.positionWS);
                clip(alpha - 0.004);
                return half4(input.color.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
