#ifndef BACKDROP_BLUR_TEST_INCLUDED
#define BACKDROP_BLUR_TEST_INCLUDED

// Written by BackdropBlurFeature every frame for the camera being rendered.
TEXTURE2D(_BackdropBlurTexture);
SAMPLER(sampler_BackdropBlurTexture);
float4 _BackdropBlurParams; // xy: texel size of level 0 in UV, z: highest filled mip level

// UV: normalized screen position. Radius: blur radius in screen pixels. Tint: element color, alpha = tint amount.
void BackdropBlur_float(float4 UV, float Radius, float4 Tint, out float4 Out)
{
#if defined(SHADERGRAPH_PREVIEW)
    float3 blur = float3(0.5, 0.5, 0.5);
#else
    // Level 0 is half resolution, so one texel of level L covers 2^(L+1) screen pixels.
    // Fractional levels blend between two mips through the trilinear sampler, so the radius changes smoothly.
    float lod = clamp(log2(max(Radius, 1.0)) - 1.0, 0.0, _BackdropBlurParams.z);
    float2 texel = _BackdropBlurParams.xy * exp2(lod);
    float2 uv = UV.xy;

    // A 3x3 tent at the chosen level hides the bilinear blockiness of the coarse mips.
    float3 sum = SAMPLE_TEXTURE2D_LOD(_BackdropBlurTexture, sampler_BackdropBlurTexture, uv, lod).rgb * 4.0;
    sum += SAMPLE_TEXTURE2D_LOD(_BackdropBlurTexture, sampler_BackdropBlurTexture, uv + float2(-texel.x, 0), lod).rgb * 2.0;
    sum += SAMPLE_TEXTURE2D_LOD(_BackdropBlurTexture, sampler_BackdropBlurTexture, uv + float2( texel.x, 0), lod).rgb * 2.0;
    sum += SAMPLE_TEXTURE2D_LOD(_BackdropBlurTexture, sampler_BackdropBlurTexture, uv + float2(0, -texel.y), lod).rgb * 2.0;
    sum += SAMPLE_TEXTURE2D_LOD(_BackdropBlurTexture, sampler_BackdropBlurTexture, uv + float2(0,  texel.y), lod).rgb * 2.0;
    sum += SAMPLE_TEXTURE2D_LOD(_BackdropBlurTexture, sampler_BackdropBlurTexture, uv + float2(-texel.x, -texel.y), lod).rgb;
    sum += SAMPLE_TEXTURE2D_LOD(_BackdropBlurTexture, sampler_BackdropBlurTexture, uv + float2( texel.x, -texel.y), lod).rgb;
    sum += SAMPLE_TEXTURE2D_LOD(_BackdropBlurTexture, sampler_BackdropBlurTexture, uv + float2(-texel.x,  texel.y), lod).rgb;
    sum += SAMPLE_TEXTURE2D_LOD(_BackdropBlurTexture, sampler_BackdropBlurTexture, uv + float2( texel.x,  texel.y), lod).rgb;
    float3 blur = sum / 16.0;
#endif

    Out = float4(lerp(blur, Tint.rgb, Tint.a), 1);
}

#endif
