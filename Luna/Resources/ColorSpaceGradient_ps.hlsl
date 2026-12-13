#include "include/FsQuad.hlsli"
#include "include/ColorSpaces.hlsli"

cbuffer uniforms : register(b1)
{
    float4 top_left;
    float4 top_right;
    float4 bottom_left;
    float4 bottom_right;
    uint color_space;
    float hdr_alpha;
};

float4 main(fs_quad_vertex vertex) : SV_Target
{
    const float4 sample = lerp(
        lerp(top_left, top_right, vertex.uv.x),
        lerp(bottom_left, bottom_right, vertex.uv.x), vertex.uv.y);
    const float4 rgba = rgb_from_space(color_space, sample);

    const bool hdr = any(rgba < 0.) || any(rgba > 1.);

    return float4(rgba.rgb, rgba.a * (hdr ? hdr_alpha : 1.0));
}
