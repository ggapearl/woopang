// 3D 모델(GLB) 재질 — URP/Unlit 과 같은 속성 이름에 「우팡 햇빛」 명암만 더한 것 (12-11 대표님 「응 추천한대로」).
// Resources/GLBSunUnlit.mat 을 거쳐 빌드에 들어간다 (코드에서만 찾는 셰이더는 빌드에서 빠진다 — 11-12 흰 모델).
// 키워드 대신 속성으로 — 반투명은 _SrcBlend/_DstBlend/_ZWrite, 잘라내기는 _AlphaClip. 런타임에 켜는 키워드 변형은 빌드에서 빠질 수 있다.
// _SunOff 1 = 명암을 미리 칠한 모델(벤처포럼 로고처럼) — 두 번 어두워지지 않게 햇빛을 끈다.
Shader "Universal Render Pipeline/WoopangSunUnlit"
{
    Properties
    {
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
        _AlphaClip ("Alpha Clip", Float) = 0
        _SunOff ("Baked Shading (1 = no sun)", Float) = 0

        [HideInInspector] _Surface ("__surface", Float) = 0
        [HideInInspector] _Blend ("__blend", Float) = 0
        [HideInInspector] _Cull ("__cull", Float) = 2
        [HideInInspector] _SrcBlend ("__src", Float) = 1
        [HideInInspector] _DstBlend ("__dst", Float) = 0
        [HideInInspector] _SrcBlendAlpha ("__srcA", Float) = 1
        [HideInInspector] _DstBlendAlpha ("__dstA", Float) = 0
        [HideInInspector] _ZWrite ("__zw", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }
        LOD 100

        Pass
        {
            Name "Unlit"

            Blend [_SrcBlend] [_DstBlend], [_SrcBlendAlpha] [_DstBlendAlpha]
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Shaders/WoopangSun.hlsl"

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
                half3 normalWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Cutoff;
                half _AlphaClip;
                half _SunOff;
                half _Surface;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = p.positionCS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS, false);   // 정규화는 조각에서 (법선 없는 모델의 0 을 NaN 으로 만들지 않게)
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(p.positionCS.z);
                return output;
            }

            half4 frag(Varyings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                if (_AlphaClip > 0.5h) clip(c.a - _Cutoff);

                // 양면 재질의 뒷면은 법선을 뒤집는다 (귀 · 꼬리 뒷면이 반대로 밝지 않게). 법선이 없는 모델은 길이 0 → 가운데 밝기
                half3 n = input.normalWS * IS_FRONT_VFACE(facing, 1.0h, -1.0h);
                half len = length(n);
                n = len > 1e-4h ? n / len : half3(0, 0, 0);

                half amt = _WPSunAmt * (1.0h - saturate(_SunOff));
                half lit = WPSunLit(n);
                c.rgb *= WPSunShade(lit, amt) * WPSunTint(lit, amt);

                c.rgb = MixFog(c.rgb, input.fogFactor);
                if (_Surface < 0.5h) c.a = 1.0h;
                return c;
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Unlit"
}
