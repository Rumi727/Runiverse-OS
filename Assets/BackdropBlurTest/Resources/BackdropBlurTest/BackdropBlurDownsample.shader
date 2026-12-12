Shader "Hidden/BackdropBlurTest/Downsample"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Blend Off Cull Off

        Pass
        {
            Name "Downsample"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _BackdropSourceTexelSize;

            half3 SampleSource(float2 uv, float2 offset)
            {
                return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv + offset * _BackdropSourceTexelSize.xy, 0).rgb;
            }

            // 13-tap downsample (Jimenez, "Next Generation Post Processing in Call of Duty: Advanced Warfare", 2014).
            // A plain 2x2 box leaves blocky, flickering mips; this filter keeps each level smooth.
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;

                half3 a = SampleSource(uv, float2(-2, -2));
                half3 b = SampleSource(uv, float2( 0, -2));
                half3 c = SampleSource(uv, float2( 2, -2));
                half3 d = SampleSource(uv, float2(-2,  0));
                half3 e = SampleSource(uv, float2( 0,  0));
                half3 f = SampleSource(uv, float2( 2,  0));
                half3 g = SampleSource(uv, float2(-2,  2));
                half3 h = SampleSource(uv, float2( 0,  2));
                half3 i = SampleSource(uv, float2( 2,  2));
                half3 j = SampleSource(uv, float2(-1, -1));
                half3 k = SampleSource(uv, float2( 1, -1));
                half3 l = SampleSource(uv, float2(-1,  1));
                half3 m = SampleSource(uv, float2( 1,  1));

                half3 color = e * 0.125
                    + (a + c + g + i) * 0.03125
                    + (b + d + f + h) * 0.0625
                    + (j + k + l + m) * 0.125;

                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
