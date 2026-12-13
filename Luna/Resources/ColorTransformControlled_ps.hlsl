#include "include/FsQuad.hlsli"

cbuffer uniforms : register(b1)
{
    float4 basis_red;
    float4 basis_green;
    float4 basis_blue;
    float4 basis_alpha;
    float4 origin;
    float4 control_weights;
    float control0;
};

Texture2D input_texture : register(t0);
Texture2D control_texture : register(t1);
SamplerState input_sampler : register(s0);

float4 main(fs_quad_vertex vertex) : SV_Target
{
    float4 sample = input_texture.Sample(input_sampler, vertex.uv);
    float control = dot(control_texture.Sample(input_sampler, vertex.uv), control_weights) + control0;
    return
        sample.r * lerp(float4(1.0, 0.0, 0.0, 0.0), basis_red, control) +
        sample.g * lerp(float4(0.0, 1.0, 0.0, 0.0), basis_green, control) +
        sample.b * lerp(float4(0.0, 0.0, 1.0, 0.0), basis_blue, control) +
        sample.a * lerp(float4(0.0, 0.0, 0.0, 1.0), basis_alpha, control) +
        origin * control;
}
