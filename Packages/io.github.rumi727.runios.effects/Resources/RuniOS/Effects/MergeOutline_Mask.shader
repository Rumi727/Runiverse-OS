// 외곽선 대상 렌더러를 깊이만 그려 마스크를 만듦. 덮인 곳은 깊이가 클리어 값이 아니게 되고, 겹치면 가장 가까운 깊이가 남음
// 파이프라인 헤더에 기대지 않도록 VP 행렬은 _MergeOutlineMatrixVP로 직접 받음 (unity_ObjectToWorld만 엔진 값을 씀)
Shader "Hidden/RuniOS/MergeOutline/Mask"
{
    Properties { _Cutoff ("Cutoff", Range(0, 1)) = 0.5 }
    SubShader
    {
        Cull Off ZWrite On ZTest LEqual ColorMask 0
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"

            float4x4 unity_ObjectToWorld;
            float4x4 _MergeOutlineMatrixVP;

            // _ObjectTex는 렌더러마다 전역으로 지정하므로 Properties에 넣지 않음 (넣으면 머티리얼 값이 전역 값을 가림)
            TEXTURE2D(_ObjectTex);
            SAMPLER(sampler_ObjectTex);
            float _Cutoff;

            struct Attributes { float4 position : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.position = mul(_MergeOutlineMatrixVP, mul(unity_ObjectToWorld, float4(input.position.xyz, 1)));
                output.uv = input.uv;
                return output;
            }

            void frag(Varyings input)
            {
                clip(SAMPLE_TEXTURE2D(_ObjectTex, sampler_ObjectTex, input.uv).a - _Cutoff);
            }
            ENDHLSL
        }
    }
}
