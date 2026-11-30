// 하늘 랜드마크 뒤 은은한 빛무리 (11-30 대표님 「하늘에 있다는 느낌으로 … 명암 및 그림자 etc.」).
// 판(Quad) 하나에 둥근 빛 — 가운데서 바깥으로 부드럽게 사라진다. 상자보다 먼저 그려 상자가 위에 덮는다 (Queue Transparent-10).
// 투명도는 R0926SkyLandmark 가 상자의 _GlobalAlpha(처음 나타나는 중 · 숨김)에 맞춰 _Alpha 로 준다.
Shader "Universal Render Pipeline/R0926SkyHalo"
{
    Properties
    {
        _Color ("Glow Color", Color) = (1, 0.97, 0.9, 1)
        _Strength ("Glow Strength", Range(0, 1)) = 0.6
        _Falloff ("Falloff (클수록 가운데로 모임)", Range(0.5, 6)) = 1.6
        _Alpha ("Alpha", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent-10"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "SkyHalo"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Cull Off
            Blend One OneMinusSrcAlpha
            ZWrite Off

            HLSLPROGRAM
            #pragma prefer_hlslcc gles
            #pragma target 2.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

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
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Strength;
                half _Falloff;
                half _Alpha;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half r = length(input.uv - 0.5) * 2.0;                 // 가운데 0 → 판 가장자리 1
                half a = pow(saturate(1.0 - r), _Falloff) * _Strength * _Color.a * _Alpha;
                return half4(_Color.rgb * a, a);                        // 미리 곱한 투명도 (Blend One OneMinusSrcAlpha)
            }
            ENDHLSL
        }
    }
}
