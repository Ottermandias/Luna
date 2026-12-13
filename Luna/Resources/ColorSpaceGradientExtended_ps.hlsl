#include "include/FsQuad.hlsli"
#include "include/ColorSpaces.hlsli"

cbuffer uniforms : register(b1)
{
    float2 basis_u;
    float2 basis_v;
    float2 uv0;
    uint color_space;
    float hdr_alpha;
};

Texture2D input_texture : register(t0);
SamplerState input_sampler : register(s0);

float4 main(fs_quad_vertex vertex) : SV_Target
{
    const float4 sample = input_texture.Sample(input_sampler, vertex.uv.x * basis_u + vertex.uv.y * basis_v + uv0);
    const float4 rgba = rgb_from_space(color_space, sample);

    const bool hdr = any(rgba < 0.) || any(rgba > 1.);

    return float4(rgba.rgb, rgba.a * (hdr ? hdr_alpha : 1.0));
}
