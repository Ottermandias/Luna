using Luna.DirectX;
using Luna.Generators;

namespace Luna;

/// <summary> Color spaces. </summary>
/// <seealso cref="ColorConverter"/>
/// <seealso cref="LunaShaders.ColorSpaceGradientUniforms"/>
/// <seealso cref="LunaShaders.ColorSpaceGradientExtendedUniforms"/>
[NamedEnum]
[Flags]
public enum ColorSpace : uint
{
    /// <summary> Standard screen Red-Green-Blue space. </summary>
    [Name("RGB")]
    Rgb = 0,

    /// <summary> Non-gamma-corrected linear Red-Green-Blue space. </summary>
    [Name("Linear RGB")]
    LinearRgb = 1,

    /// <summary> CIE XYZ space with standard illuminant D65. </summary>
    [Name("XYZ with D65")]
    XyzD65 = 2,

    /// <summary> CIE XYZ space with standard illuminant D50. </summary>
    [Name("XYZ with D50")]
    XyzD50 = 3,

    /// <summary> CIE LUV space with standard illuminant D65. </summary>
    [Name("CIE LUV")]
    CieLuv = 4,

    /// <summary> CIE LCh(uv) space with standard illuminant D65. Cylindrical version of <see cref="CieLuv"/>. </summary>
    [Name("CIE LCh(uv)")]
    CieLchuv = CieLuv | Cylindrical,

    /// <summary> CIE L*a*b* space with standard illuminant D50. </summary>
    [Name("CIE L*a*b* with D50")]
    CieLabD65 = 5,

    /// <summary> CIE LCh(ab) space with standard illuminant D65. Cylindrical version of <see cref="CieLabD65"/>. </summary>
    [Name("CIE LCh(ab) with D65")]
    CieLchD65 = CieLabD65 | Cylindrical,

    /// <summary> CIE L*a*b* space with standard illuminant D50. </summary>
    [Name("CIE L*a*b* with D50")]
    CieLabD50 = 6,

    /// <summary> CIE LCh(ab) space with standard illuminant D50. Cylindrical version of <see cref="CieLabD50"/>. </summary>
    [Name("CIE LCh(ab) with D50")]
    CieLchD50 = CieLabD50 | Cylindrical,

    /// <summary> Oklab space with standard illuminant D65. </summary>
    [Name("Oklab")]
    Oklab = 7,

    /// <summary> Oklch space with standard illuminant D65. Cylindrical version of <see cref="Oklab"/>. </summary>
    [Name("Oklch")]
    Oklch = Oklab | Cylindrical,

    /// <summary> Mask to extract the transform between spaces that use plain cartesian coordinates. </summary>
    /// <remarks> This member supports Luna's infrastructure and should not be used directly by callers. </remarks>
    [Name(Omit: true)]
    TransformMask = 0x00FFFFFF,

    /// <summary> Space based on a cartesian coordinate system. </summary>
    /// <remarks> This member supports Luna's infrastructure and should not be used directly by callers. </remarks>
    [Name(Omit: true)]
    Cartesian = 0x00000000,

    /// <summary> Space based on a cylindrical coordinate system. </summary>
    /// <remarks> This member supports Luna's infrastructure and should not be used directly by callers. </remarks>
    [Name(Omit: true)]
    Cylindrical = 0x01000000,

    /// <summary> Hue-Saturation-Value space. </summary>
    [Name("HSV")]
    Hsv = 0x02000000,

    /// <summary> Hue-Saturation-Luminosity space. </summary>
    [Name("HSL")]
    Hsl = 0x03000000,

    /// <summary> Hue-White-Black space. </summary>
    [Name("HWB")]
    Hwb = 0x04000000,

    /// <summary> Mask to extract the shape of the coordinate system. </summary>
    /// <remarks> This member supports Luna's infrastructure and should not be used directly by callers. </remarks>
    [Name(Omit: true)]
    ShapeMask = 0x7F000000,

    /// <summary> Premultiplied variant of a space, to improve operations on coordinates that don't have equal relevance. </summary>
    [Name(Omit: true)]
    Premultiplied = 0x80000000,
}
