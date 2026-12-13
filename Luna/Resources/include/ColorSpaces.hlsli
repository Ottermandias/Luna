#ifndef COLOR_SPACES_HLSLI_INCLUDED
#define COLOR_SPACES_HLSLI_INCLUDED

#include "Math.hlsli"

static const uint color_space_transform_mask = 0x000000FF;
static const uint color_space_shape_mask     = 0x7F000000;
static const uint color_space_premultiplied  = 0x80000000;

static const uint color_space_cartesian   = 0x00000000;
static const uint color_space_cylindrical = 0x01000000;
static const uint color_space_hsv         = 0x02000000;
static const uint color_space_hsl         = 0x03000000;
static const uint color_space_hwb         = 0x04000000;

static const uint color_space_rgb        = color_space_cartesian   | 0x0;
static const uint color_space_linrgb     = color_space_cartesian   | 0x1;
static const uint color_space_xyz_d65    = color_space_cartesian   | 0x2;
static const uint color_space_xyz_d50    = color_space_cartesian   | 0x3;
static const uint color_space_cieluv     = color_space_cartesian   | 0x4;
static const uint color_space_cielchuv   = color_space_cylindrical | color_space_cieluv;
static const uint color_space_cielab_d65 = color_space_cartesian   | 0x5;
static const uint color_space_cielch_d65 = color_space_cylindrical | color_space_cielab_d65;
static const uint color_space_cielab_d50 = color_space_cartesian   | 0x6;
static const uint color_space_cielch_d50 = color_space_cylindrical | color_space_cielab_d50;
static const uint color_space_oklab      = color_space_cartesian   | 0x7;
static const uint color_space_oklch      = color_space_cylindrical | color_space_oklab;

static const float3 white_d50 = float3(0.3457 / 0.3585, 1.0, (1.0 - 0.3457 - 0.3585) / 0.3585);
static const float3 white_d65 = float3(0.3127 / 0.3290, 1.0, (1.0 - 0.3127 - 0.3290) / 0.3290);

static float3x3 t_float3x3(float a, float b, float c, float d, float e, float f, float g, float h, float i)
{
    return float3x3(a, d, g, b, e, h, c, f, i);
}

static const float3x3 linrgb_from_xyz_d65_mat = t_float3x3(
    12831. / 3959., -851781. / 878810.,   705. / 12673.,
     -329. /  214., 1648619. / 878810., -2585. / 12673.,
    -1974. / 3959.,   36519. / 878810.,   705. /   667.
);

static const float3x3 xyz_d65_from_linrgb_mat = t_float3x3(
    506752. / 1228815.,  87098. / 409605.,    7918. /  409605.,
     87881. /  245763., 175762. / 245763.,   87881. /  737289.,
     12673. /   70218.,  12673. / 175545., 1001167. / 1053270.
);

static const float3x3 xyz_d50_from_d65_mat = t_float3x3(
    1.0479297925449969,    0.02962780877005599,  -0.009243040646204504,
    0.022946870601609652,  0.9904344267538799,    0.015055191490298152,
   -0.05019226628920524,  -0.017073799063418826,  0.7518742814281371
);

static const float3x3 xyz_d65_from_d50_mat = t_float3x3(
    0.955473421488075,   -0.0283697093338637,    0.012314014864481998,
   -0.02309845494876471,  1.0099953980813041,   -0.020507649298898964,
    0.06325924320057072,  0.021041441191917323,  1.330365926242124
);

static const float3x3 lms3_from_linrgb_mat = t_float3x3(
    0.4122214708, 0.2119034982, 0.0883024619,
    0.5363325363, 0.6806995451, 0.2817188376,
    0.0514459929, 0.1073969566, 0.6299787005
);

static const float3x3 linrgb_from_lms3_mat = t_float3x3(
    4.0767416621, -1.2684380046, -0.0041960863,
   -3.3077115913,  2.6097574011, -0.7034186147,
    0.2309699292, -0.3413193965,  1.7076147010
);

static const float3x3 oklab_from_lms_mat = t_float3x3(
    0.2104542553,  1.9779984951,  0.0259040371,
    0.7936177850, -2.4285922050,  0.7827717662,
   -0.0040720468,  0.4505937099, -0.8086757660
);

static const float3x3 lms_from_oklab_mat = t_float3x3(
    1.0,           1.0,           1.0,
    0.3963377774, -0.1055613458, -0.0894841775,
    0.2158037573, -0.0638541728, -1.2914855480
);

float4 cartesian_premultiply(const float4 cartesian)
{
    return float4(cartesian.rgb * cartesian.a, cartesian.a);
}

float4 cartesian_unpremultiply(const float4 cartesian)
{
    return float4(cartesian.rgb / (cartesian.a + epsilon), cartesian.a);
}

float3 hsv_premultiply(const float3 hsv)
{
    const float pms = hsv.y * hsv.z;
    return float3(hsv.x * pms, pms, hsv.z);
}

float4 hsv_premultiply(const float4 hsv)
{
    const float pmv = hsv.z * hsv.a;
    const float pms = hsv.y * pmv;
    return float4(hsv.x * pms, pms, pmv, hsv.a);
}

float3 hsv_unpremultiply(const float3 hsv)
{
    return float3(hsv.x / (hsv.y + epsilon), hsv.y / (hsv.z + epsilon), hsv.z);
}

float4 hsv_unpremultiply(const float4 hsv)
{
    return float4(hsv.x / (hsv.y + epsilon), hsv.y / (hsv.z + epsilon), hsv.z / (hsv.a + epsilon), hsv.a);
}

float3 hsl_premultiply(const float3 hsl)
{
    const float pms = hsl.y * min(hsl.z, 1. - hsl.z) * 2.;
    return float3(hsl.x * pms, pms, hsl.z);
}

float4 hsl_premultiply(const float4 hsl)
{
    const float pml = hsl.z * hsl.a;
    const float pms = hsl.y * min(pml, hsl.a - pml) * 2.;
    return float4(hsl.x * pms, pms, pml, hsl.a);
}

float3 hsl_unpremultiply(const float3 hsl)
{
    return float3(hsl.x / (hsl.y + epsilon), hsl.y / (min(hsl.z, 1. - hsl.z) * 2. + epsilon), hsl.z);
}

float4 hsl_unpremultiply(const float4 hsl)
{
    return float4(hsl.x / (hsl.y + epsilon), hsl.y / (min(hsl.z, hsl.a - hsl.z) * 2. + epsilon), hsl.z / (hsl.a + epsilon), hsl.a);
}

float3 hwb_premultiply(const float3 hwb)
{
    return float3(hwb.x * max(0., 1. - hwb.y - hwb.z), hwb.yz);
}

float4 hwb_premultiply(const float4 hwb)
{
    const float2 pmwb = hwb.yz * hwb.a;
    return float4(hwb.x * max(0., hwb.a - pmwb.x - pmwb.y), pmwb, hwb.a);
}

float3 hwb_unpremultiply(const float3 hwb)
{
    return float3(hwb.x / max(epsilon, 1. - hwb.y - hwb.z), hwb.yz);
}

float4 hwb_unpremultiply(const float4 hwb)
{
    return float4(hwb.x / max(epsilon, hwb.a - hwb.y - hwb.z), hwb.yz / (hwb.a + epsilon), hwb.a);
}

float3 cylindrical_premultiply(const float3 cylindrical)
{
    return float3(cylindrical.xy, cylindrical.z * cylindrical.y);
}

float4 cylindrical_premultiply(const float4 cylindrical)
{
    const float2 pmlc = cylindrical.xy * cylindrical.a;
    return float4(pmlc, cylindrical.z * pmlc.y, cylindrical.a);
}

float3 cylindrical_unpremultiply(const float3 cylindrical)
{
    return float3(cylindrical.xy, cylindrical.z / (cylindrical.y + epsilon));
}

float4 cylindrical_unpremultiply(const float4 cylindrical)
{
    return float4(cylindrical.xy / (cylindrical.a + epsilon), cylindrical.z / (cylindrical.y + epsilon), cylindrical.a);
}

float3 cartesian_from_cylindrical(const float3 cylindrical)
{
    return float3(cylindrical.x, cartesian_from_polar(cylindrical.yz));
}

float4 cartesian_from_cylindrical(const float4 cylindrical)
{
    return float4(cartesian_from_cylindrical(cylindrical.xyz), cylindrical.a);
}

float3 cylindrical_from_cartesian(const float3 cartesian)
{
    return float3(cartesian.x, polar_from_cartesian(cartesian.yz));
}

float4 cylindrical_from_cartesian(const float4 cartesian)
{
    return float4(cylindrical_from_cartesian(cartesian.xyz), cartesian.a);
}

// HSV <-> RGB conversions from https://web.archive.org/web/20200207113336/http://lolengine.net/blog/2013/07/27/rgb-to-hsv-in-glsl

float3 rgb_from_hue(const float hue)
{
    static const float3 k = float3(1., 2. / 3., 1. / 3.);
    const float3 p = abs(frac(hue / tau + k) * 6. - 3.);
    return saturate(p - 1.);
}

float3 rgb_from_hsv(const float3 hsv)
{
    return hsv.z * lerp(1., rgb_from_hue(hsv.x), hsv.y);
}

float4 rgb_from_hsv(const float4 hsv)
{
    return float4(rgb_from_hsv(hsv.xyz), hsv.a);
}

float3 hsv_from_rgb(const float3 rgb)
{
    static const float4 k = float4(0., -1. / 3., 2. / 3., -1.);
    const float4 p = rgb.g < rgb.b ? float4(rgb.bg, k.wz) : float4(rgb.gb, k.xy);
    const float4 q = rgb.r < p.x ? float4(p.xyw, rgb.r) : float4(rgb.r, p.yzx);

    const float d = q.x - min(q.w, q.y);
    return float3(abs(q.z + (q.w - q.y) / (6. * d + epsilon)) * tau, d / (q.x + epsilon), q.x);
}

float4 hsv_from_rgb(const float4 rgb)
{
    return float4(hsv_from_rgb(rgb.rgb), rgb.a);
}

float3 rgb_from_hsl(const float3 hsl)
{
    const float chroma = (1. - abs(hsl.z * 2. - 1.)) * hsl.y;
    return rgb_from_hue(hsl.x) * chroma + (hsl.z - chroma * 0.5);
}

float4 rgb_from_hsl(const float4 hsl)
{
    return float4(rgb_from_hsl(hsl.xyz), hsl.a);
}

float3 hsl_from_hsv(const float3 hsv)
{
    const float l = hsv.z * (1. - hsv.y * 0.5);
    return float3(hsv.x, (hsv.z - l) / (min(l, 1. - l) + epsilon), l);
}

float4 hsl_from_hsv(const float4 hsv)
{
    return float4(hsl_from_hsv(hsv.xyz), hsv.a);
}

float3 hwb_from_hsv(const float3 hsv)
{
    return float3(hsv.x, (1. - hsv.y) * hsv.z, 1. - hsv.z);
}

float4 hwb_from_hsv(const float4 hsv)
{
    return float4(hwb_from_hsv(hsv.xyz), hsv.a);
}

float3 hsv_from_hwb(const float3 hwb)
{
    const float wb_scale = rcp(max(1., hwb.y + hwb.z));
    const float v = 1. - hwb.z * wb_scale;
    return float3(hwb.x, 1. - (hwb.y * wb_scale) / v, v);
}

float4 hsv_from_hwb(const float4 hwb)
{
    return float4(hsv_from_hwb(hwb.xyz), hwb.a);
}

float3 linrgb_from_rgb(const float3 rgb)
{
    const float3 abs_rgb = abs(rgb);
    return sign(rgb) * lerp(pow((abs_rgb + 0.055) / 1.055, 2.4), abs_rgb / 12.92, step(abs_rgb, 0.04045));
}

float4 linrgb_from_rgb(const float4 rgb)
{
    return float4(linrgb_from_rgb(rgb.rgb), rgb.a);
}

float3 rgb_from_linrgb(const float3 linrgb)
{
    const float3 abs_rgb = abs(linrgb);
    return sign(linrgb) * lerp(1.055 * pow(abs_rgb, 1. / 2.4) - 0.055, 12.92 * abs_rgb, step(abs_rgb, 0.0031308));
}

float4 rgb_from_linrgb(const float4 linrgb)
{
    return float4(rgb_from_linrgb(linrgb.rgb), linrgb.a);
}

float3 linrgb_from_xyz_d65(const float3 xyz_d65)
{
    return mul(linrgb_from_xyz_d65_mat, xyz_d65);
}

float4 linrgb_from_xyz_d65(const float4 xyz_d65)
{
    return float4(linrgb_from_xyz_d65(xyz_d65.xyz), xyz_d65.a);
}

float3 xyz_d65_from_linrgb(const float3 linrgb)
{
    return mul(xyz_d65_from_linrgb_mat, linrgb);
}

float4 xyz_d65_from_linrgb(const float4 linrgb)
{
    return float4(xyz_d65_from_linrgb(linrgb.rgb), linrgb.a);
}

float3 xyz_d50_from_d65(const float3 xyz_d65)
{
    return mul(xyz_d50_from_d65_mat, xyz_d65);
}

float4 xyz_d50_from_d65(const float4 xyz_d65)
{
    return float4(xyz_d50_from_d65(xyz_d65.xyz), xyz_d65.a);
}

float3 xyz_d65_from_d50(const float3 xyz_d50)
{
    return mul(xyz_d65_from_d50_mat, xyz_d50);
}

float4 xyz_d65_from_d50(const float4 xyz_d50)
{
    return float4(xyz_d65_from_d50(xyz_d50.xyz), xyz_d50.a);
}

float3 linrgb_from_xyz_d50(const float3 xyz_d50)
{
    return mul(mul(linrgb_from_xyz_d65_mat, xyz_d65_from_d50_mat), xyz_d50);
}

float4 linrgb_from_xyz_d50(const float4 xyz_d50)
{
    return float4(linrgb_from_xyz_d50(xyz_d50.xyz), xyz_d50.a);
}

float3 xyz_d50_from_linrgb(const float3 linrgb)
{
    return mul(mul(xyz_d50_from_d65_mat, xyz_d65_from_linrgb_mat), linrgb);
}

float4 xyz_d50_from_linrgb(const float4 linrgb)
{
    return float4(xyz_d50_from_linrgb(linrgb.rgb), linrgb.a);
}

float3 xyz_from_cielab(const float3 cielab, const float3 white)
{
    const float y = cielab.x / 1.16 + 0.16 / 1.16;
    const float3 v = float3(cielab.y / 5. + y, y, y - cielab.z / 2.);
    const float3 v3 = v * v * v;
    const float3 xyz = lerp(v3, v * (108. / 841.) - 432. / 24389., step(v, 6. / 29.));

    return white * xyz;
}

float4 xyz_from_cielab(const float4 cielab, const float3 white)
{
    return float4(xyz_from_cielab(cielab.xyz, white), cielab.a);
}

float3 cielab_from_xyz(float3 xyz, const float3 white)
{
    xyz /= white;
    const float3 v = lerp(odd_pow(xyz, 1. / 3.), xyz * (841. / 108.) + 4. / 29., step(xyz, 216. / 24389.));
    return float3(v.y * 1.16 - 0.16, (v.x - v.y) * 5., (v.y - v.z) * 2.);
}

float4 cielab_from_xyz(const float4 xyz, const float3 white)
{
    return float4(cielab_from_xyz(xyz.xyz, white), xyz.a);
}

float3 cieluv_from_xyz_d65(const float3 xyz_d65)
{
    const float l = lerp(odd_pow(xyz_d65.y, 1. / 3.) * 1.16 - 0.16, xyz_d65.y * (243.89 / 27.), step(xyz_d65.y, 216. / 24389.));
    const float2 uv_prime = xyz_d65.xy * float2(4., 9.) / (dot(xyz_d65, float3(1., 15., 3.)) + epsilon);
    return float3(l, 13. * l * (uv_prime - float2(0.19783, 0.46832)));
}

float4 cieluv_from_xyz_d65(const float4 xyz_d65)
{
    return float4(cieluv_from_xyz_d65(xyz_d65.xyz), xyz_d65.a);
}

float3 xyz_d65_from_cieluv(const float3 cieluv)
{
    const float2 uv_prime = cieluv.yz / (cieluv.x + epsilon) / 13. + float2(0.19783, 0.46832);
    const float v = cieluv.x / 1.16 + 0.16 / 1.16;
    const float y = cieluv.x > 0.08 ? v * v * v : cieluv.x * (27. / 243.89);
    const float2 xz = float2(9. * uv_prime.x, dot(float3(uv_prime, 1.), float3(-3., -20., 12.))) * (y * 0.25 / uv_prime.y);
    return float3(xz.x, y, xz.y);
}

float4 xyz_d65_from_cieluv(const float4 cieluv)
{
    return float4(xyz_d65_from_cieluv(cieluv.xyz), cieluv.a);
}

float3 oklab_from_linrgb(const float3 linrgb)
{
    const float3 lms3 = mul(lms3_from_linrgb_mat, linrgb);
    const float3 lms = odd_pow(lms3, 1. / 3.);
    return mul(oklab_from_lms_mat, lms);
}

float4 oklab_from_linrgb(const float4 linrgb)
{
    return float4(oklab_from_linrgb(linrgb.rgb), linrgb.a);
}

float3 linrgb_from_oklab(const float3 oklab)
{
    const float3 lms = mul(lms_from_oklab_mat, oklab);
    const float3 lms3 = lms * lms * lms;
    return mul(linrgb_from_lms3_mat, lms3);
}

float4 linrgb_from_oklab(const float4 oklab)
{
    return float4(linrgb_from_oklab(oklab.xyz), oklab.a);
}

float4 space_from_rgb(const uint color_space, const float4 rgb)
{
    float4 color;
    switch (color_space & color_space_transform_mask)
    {
    case color_space_linrgb:
        color = linrgb_from_rgb(rgb);
        break;
    case color_space_xyz_d65:
        color = xyz_d65_from_linrgb(linrgb_from_rgb(rgb));
        break;
    case color_space_xyz_d50:
        color = xyz_d50_from_linrgb(linrgb_from_rgb(rgb));
        break;
    case color_space_cieluv:
        color = cieluv_from_xyz_d65(xyz_d65_from_linrgb(linrgb_from_rgb(rgb)));
        break;
    case color_space_cielab_d65:
        color = cielab_from_xyz(xyz_d65_from_linrgb(linrgb_from_rgb(rgb)), white_d65);
        break;
    case color_space_cielab_d50:
        color = cielab_from_xyz(xyz_d50_from_linrgb(linrgb_from_rgb(rgb)), white_d50);
        break;
    case color_space_oklab:
        color = oklab_from_linrgb(linrgb_from_rgb(rgb));
        break;
    default:
        color = rgb;
        break;
    }

    bool premultiplied = (color_space & color_space_premultiplied) != 0;

    switch (color_space & color_space_shape_mask)
    {
    case color_space_cylindrical:
        color = cylindrical_from_cartesian(color);
        return premultiplied ? cylindrical_premultiply(color) : color;
    case color_space_hsv:
        color = hsv_from_rgb(color);
        return premultiplied ? hsv_premultiply(color) : color;
    case color_space_hsl:
        color = hsl_from_hsv(hsv_from_rgb(color));
        return premultiplied ? hsl_premultiply(color) : color;
    case color_space_hwb:
        color = hwb_from_hsv(hsv_from_rgb(color));
        return premultiplied ? hsv_premultiply(color) : color;
    default:
        return premultiplied ? cartesian_premultiply(color) : color;
    }
}

float4 rgb_from_space(const uint color_space, float4 color)
{
    bool premultiplied = (color_space & color_space_premultiplied) != 0;

    switch (color_space & color_space_shape_mask)
    {
    case color_space_cylindrical:
        color = cartesian_from_cylindrical(premultiplied ? cylindrical_unpremultiply(color) : color);
        break;
    case color_space_hsv:
        color = rgb_from_hsv(premultiplied ? hsv_unpremultiply(color) : color);
        break;
    case color_space_hsl:
        color = rgb_from_hsl(premultiplied ? hsl_unpremultiply(color) : color);
        break;
    case color_space_hwb:
        color = rgb_from_hsv(hsv_from_hwb(premultiplied ? hwb_unpremultiply(color) : color));
        break;
    default:
        color = premultiplied ? cartesian_unpremultiply(color) : color;
        break;
    }

    switch (color_space & color_space_transform_mask)
    {
    case color_space_linrgb:
        return rgb_from_linrgb(color);
    case color_space_xyz_d65:
        return rgb_from_linrgb(linrgb_from_xyz_d65(color));
    case color_space_xyz_d50:
        return rgb_from_linrgb(linrgb_from_xyz_d50(color));
    case color_space_cieluv:
        return rgb_from_linrgb(linrgb_from_xyz_d65(xyz_d65_from_cieluv(color)));
    case color_space_cielab_d65:
        return rgb_from_linrgb(linrgb_from_xyz_d65(xyz_from_cielab(color, white_d65)));
    case color_space_cielab_d50:
        return rgb_from_linrgb(linrgb_from_xyz_d50(xyz_from_cielab(color, white_d50)));
    case color_space_oklab:
        return rgb_from_linrgb(linrgb_from_oklab(color));
    default:
        return color;
    }
}

#endif
