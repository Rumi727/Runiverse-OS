// MergeOutline의 전체 화면 패스 모음. core RP의 Common.hlsl만 쓰므로 URP/HDRP 공용
// 픽셀 좌표는 모두 SV_Position 기준이며, 저해상도 텍스처의 픽셀 p는 풀해상도 [p * ds, p * ds + ds) 범위를 대표함
Shader "Hidden/RuniOS/MergeOutline"
{
    Properties
    {
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"

    #define EMPTY_SEED 0xFFFF

    float4 _ZBufferParams;

    // 풀해상도 마스크 깊이 (MergeOutline_Mask.shader)
    Texture2D<float> _MaskDepth;
    // xy: 풀해상도 크기, zw: 1 / 크기
    float4 _MaskSize;
    // xy: 저해상도 크기, zw: 1 / 크기
    float4 _LowSize;
    // 저해상도 처리 사각형 (xMin, yMin, xMax, yMax). 밖은 이전 사용 내용이 남아 있을 수 있으므로 읽지 않음
    float4 _LowRect;
    float _Downsample;

    Texture2D<uint2> _Seeds;
    float _StepSize;

    TEXTURE2D(_Blur);
    SAMPLER(sampler_Blur);

    float4 _Color;
    float _Width;
    float _Softness;
    float _Hardness;
    // 선형 깊이에 더하는 값. Normal은 양수(멀게), OccludedOnly는 음수(가깝게)
    float _DepthBias;

    struct Attributes { uint vertexID : SV_VertexID; };
    struct Varyings { float4 positionCS : SV_POSITION; };

    Varyings Vert(Attributes input)
    {
        Varyings output;
        output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
        return output;
    }

    bool IsCovered(float rawDepth)
    {
    #if UNITY_REVERSED_Z
        return rawDepth > 0;
    #else
        return rawDepth < 1;
    #endif
    }

    // 저해상도 픽셀이 대표하는 풀해상도 마스크 픽셀
    int2 MaskCoord(int2 lowPixel)
    {
        int ds = (int)_Downsample;
        return min((lowPixel * ds) + (ds / 2), int2(_MaskSize.xy) - 1);
    }

    // LinearEyeDepth의 역변환에 바이어스를 더함
    float BiasedRawDepth(float eyeDepth)
    {
        float biased = max(eyeDepth + _DepthBias, 1e-5);
        return ((1.0 / biased) - _ZBufferParams.w) / _ZBufferParams.z;
    }

    // 처리 사각형 밖은 읽지 않도록 가장자리 텍셀 중심으로 클램프
    float2 SampleBlur(float2 uv)
    {
        float2 uvMin = (_LowRect.xy + 0.5) * _LowSize.zw;
        float2 uvMax = (_LowRect.zw - 0.5) * _LowSize.zw;
        return SAMPLE_TEXTURE2D_LOD(_Blur, sampler_Blur, clamp(uv, uvMin, uvMax), 0).rg;
    }

    // 가운데(0.3) + 양옆(0.25 * 2) + 그 바깥(0.1 * 2) = 1
    static const float blurWeights[3] = { 0.3, 0.25, 0.1 };

    float2 FragBlur(Varyings input, float2 direction)
    {
        float2 uv = input.positionCS.xy * _LowSize.zw;
        float2 center = SampleBlur(uv);
        float coverage = center.x * blurWeights[0];
        float depth = center.y;

        for (int j = 1; j < 3; j++)
        {
            float2 offset = direction * _LowSize.zw * (j * _Width);
            float2 a = SampleBlur(uv + offset);
            float2 b = SampleBlur(uv - offset);

            // 덮임은 가중치 합, 깊이는 가장 가까운 값을 전파
            coverage += (a.x + b.x) * blurWeights[j];
            depth = max(depth, max(a.y, b.y));
        }
        return float2(coverage, depth);
    }
    ENDHLSL

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        // 0: JFA 초기화. 덮인 저해상도 픽셀은 자기 좌표를 씨앗으로 가짐
        Pass
        {
            Name "JfaInit"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            uint2 Frag(Varyings input) : SV_Target
            {
                int2 pixel = int2(input.positionCS.xy);
                return IsCovered(_MaskDepth.Load(int3(MaskCoord(pixel), 0))) ? uint2(pixel) : uint2(EMPTY_SEED, EMPTY_SEED);
            }
            ENDHLSL
        }

        // 1: JFA 전파. _StepSize 간격 3x3 이웃 중 가장 가까운 씨앗을 고름
        Pass
        {
            Name "JfaFlood"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            uint2 Frag(Varyings input) : SV_Target
            {
                int2 pixel = int2(input.positionCS.xy);
                int stepSize = (int)_StepSize;
                int2 rectMin = int2(_LowRect.xy);
                int2 rectMax = int2(_LowRect.zw);

                uint2 best = uint2(EMPTY_SEED, EMPTY_SEED);
                int bestDistance = 0x7FFFFFFF;
                for (int y = -1; y <= 1; y++)
                {
                    for (int x = -1; x <= 1; x++)
                    {
                        int2 coord = pixel + (int2(x, y) * stepSize);
                        if (any(coord < rectMin) || any(coord >= rectMax))
                            continue;

                        uint2 seed = _Seeds.Load(int3(coord, 0));
                        if (seed.x == EMPTY_SEED)
                            continue;

                        int2 offset = int2(seed) - pixel;
                        int offsetLength = dot(offset, offset);
                        if (offsetLength < bestDistance)
                        {
                            bestDistance = offsetLength;
                            best = seed;
                        }
                    }
                }
                return best;
            }
            ENDHLSL
        }

        // 2: JFA 합성. 씨앗까지 거리로 외곽선을 그리고, 씨앗의 깊이로 카메라 깊이 버퍼와 하드웨어 비교
        Pass
        {
            Name "JfaComposite"
            ZTest [_ZTest]
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Frag(Varyings input, out float depth : SV_Depth) : SV_Target
            {
                int2 pixel = int2(input.positionCS.xy);
                if (IsCovered(_MaskDepth.Load(int3(pixel, 0))))
                    discard;

                uint2 seed = _Seeds.Load(int3(pixel / (int)_Downsample, 0));
                if (seed.x == EMPTY_SEED)
                    discard;

                int2 seedPixel = MaskCoord(int2(seed));
                float dist = distance(float2(seedPixel) + 0.5, input.positionCS.xy);
                if (dist > _Width)
                    discard;

                depth = BiasedRawDepth(LinearEyeDepth(_MaskDepth.Load(int3(seedPixel, 0)), _ZBufferParams));

                float alpha = 1.0 - smoothstep(_Width * (1.0 - _Softness), _Width, dist);
                return float4(_Color.rgb, _Color.a * alpha);
            }
            ENDHLSL
        }

        // 3: 블러 준비. x: 덮임, y: 1 / 선형 깊이 (빈 곳은 0, 가까울수록 큼)
        Pass
        {
            Name "BlurPrepare"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float2 Frag(Varyings input) : SV_Target
            {
                float rawDepth = _MaskDepth.Load(int3(MaskCoord(int2(input.positionCS.xy)), 0));
                return IsCovered(rawDepth) ? float2(1, 1.0 / LinearEyeDepth(rawDepth, _ZBufferParams)) : float2(0, 0);
            }
            ENDHLSL
        }

        // 4: 가로 블러
        Pass
        {
            Name "BlurHorizontal"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float2 Frag(Varyings input) : SV_Target { return FragBlur(input, float2(1, 0)); }
            ENDHLSL
        }

        // 5: 세로 블러
        Pass
        {
            Name "BlurVertical"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float2 Frag(Varyings input) : SV_Target { return FragBlur(input, float2(0, 1)); }
            ENDHLSL
        }

        // 6: 블러 합성
        Pass
        {
            Name "BlurComposite"
            ZTest [_ZTest]
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Frag(Varyings input, out float depth : SV_Depth) : SV_Target
            {
                float2 blurred = SampleBlur((input.positionCS.xy / _Downsample) * _LowSize.zw);
                float original = IsCovered(_MaskDepth.Load(int3(int2(input.positionCS.xy), 0))) ? 1 : 0;

                // 원본 마스크 안쪽은 지우고, 선명도 조절
                float alpha = saturate(pow(blurred.x * (1.0 - original), 0.5) * _Hardness);
                if (alpha < 0.01 || blurred.y <= 0.0001)
                    discard;

                depth = BiasedRawDepth(1.0 / blurred.y);
                return float4(_Color.rgb, _Color.a * alpha);
            }
            ENDHLSL
        }
    }
}
