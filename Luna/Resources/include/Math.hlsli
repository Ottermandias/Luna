#ifndef MATH_HLSLI_INCLUDED
#define MATH_HLSLI_INCLUDED

static const float pi = 3.14159265358979323846;
static const float tau = pi * 2.0;
static const float epsilon = 1e-20;

float odd_pow(const float base, const float exponent)
{
    return sign(base) * pow(abs(base), exponent);
}

float2 odd_pow(const float2 base, const float2 exponent)
{
    return sign(base) * pow(abs(base), exponent);
}

float3 odd_pow(const float3 base, const float3 exponent)
{
    return sign(base) * pow(abs(base), exponent);
}

float4 odd_pow(const float4 base, const float4 exponent)
{
    return sign(base) * pow(abs(base), exponent);
}

float2 complex_unit(const float theta)
{
    float2 result;
    sincos(theta, result.y, result.x);
    return result;
}

float2 cartesian_from_polar(const float rho, const float theta)
{
    return rho * complex_unit(theta);
}

float2 cartesian_from_polar(const float2 polar)
{
    return polar.x * complex_unit(polar.y);
}

float2 polar_from_cartesian(const float2 cartesian)
{
    return cartesian == float2(0.0, 0.0)
        ? cartesian
        : float2(length(cartesian), atan2(cartesian.y, cartesian.x));
}

#endif
