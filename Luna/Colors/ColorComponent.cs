using Luna.Generators;

namespace Luna;

/// <summary> Color components, with names, descriptions, units, etc. </summary>
[NamedEnum]
[TooltipEnum]
public enum ColorComponent : uint
{
    /// <summary> Red component. Goes from 0 to 1. Can be displayed as a percentage, or scaled by <see cref="byte.MaxValue"/>. </summary>
    [Name("R")]
    [Tooltip("Red")]
    Red,

    /// <summary> Green component. Goes from 0 to 1. Can be displayed as a percentage, or scaled by <see cref="byte.MaxValue"/>. </summary>
    [Name("G")]
    [Tooltip("Green")]
    Green,

    /// <summary> Blue component. Goes from 0 to 1. Can be displayed as a percentage, or scaled by <see cref="byte.MaxValue"/>. </summary>
    [Name("B")]
    [Tooltip("Blue")]
    Blue,

    /// <summary> Opacity (alpha) component. Goes from 0 to 1. Can be displayed as a percentage, or scaled by <see cref="byte.MaxValue"/>. </summary>
    [Name("A")]
    [Tooltip("Alpha")]
    Alpha,

    /// <summary> Hue component, as a signed angle from the color space's reference hue, in radians. </summary>
    [Name("H")]
    [Tooltip("Hue")]
    Hue,

    /// <summary> Saturation component. Goes from 0 to 1. Can be displayed as a percentage. </summary>
    /// <remarks> Cannot be negative. Take the absolute value and increment/decrement the <see cref="Hue"/> by pi instead. </remarks>
    /// <seealso cref="Chroma"/>
    [Name("S")]
    [Tooltip("Saturation")]
    Saturation,

    /// <summary> Value component. Goes from 0 to 1. Can be displayed as a percentage. </summary>
    [Name("V")]
    [Tooltip("Value")]
    Value,

    /// <summary> Lightness component. Goes from 0 to 1. Can be displayed as a percentage. </summary>
    [Name("L")]
    [Tooltip("Lightness")]
    Lightness,

    /// <summary> Whiteness component. Goes from 0 to 1. Can be displayed as a percentage. </summary>
    [Name("W")]
    [Tooltip("Whiteness")]
    Whiteness,

    /// <summary> Blackness component. Goes from 0 to 1. Can be displayed as a percentage. </summary>
    [Name("B")]
    [Tooltip("Blackness")]
    Blackness,

    /// <summary> X component. Goes from 0 to a color-space-defined maximum. </summary>
    /// <seealso cref="ColorConverter.WhiteD65"/>
    /// <seealso cref="ColorConverter.WhiteD50"/>
    [Name("X")]
    [Tooltip("X")]
    X,

    /// <summary> Y component. Goes from 0 to 1. </summary>
    [Name("Y")]
    [Tooltip("Y")]
    Y,

    /// <summary> Z component. Goes from 0 to a color-space-defined maximum. </summary>
    /// <seealso cref="ColorConverter.WhiteD65"/>
    /// <seealso cref="ColorConverter.WhiteD50"/>
    [Name("Z")]
    [Tooltip("Z")]
    Z,

    /// <summary> U chrominance component. Range is color-space-defined. </summary>
    /// <seealso cref="GreenRed"/>
    [Name("u")]
    [Tooltip("U chrominance")]
    U,

    /// <summary> V chrominance component. Range is color-space-defined. </summary>
    /// <seealso cref="BlueYellow"/>
    [Name("v")]
    [Tooltip("V chrominance")]
    V,

    /// <summary> Chroma component. Goes from 0 to a color-space-defined maximum. </summary>
    /// <remarks> Cannot be negative. Take the absolute value and increment/decrement the <see cref="Hue"/> by pi instead. </remarks>
    /// <seealso cref="Saturation"/>
    [Name("C")]
    [Tooltip("Chroma")]
    Chroma,

    /// <summary> Green-Red chrominance component. Range is color-space-defined. </summary>
    /// <seealso cref="U"/>
    [Name("a")]
    [Tooltip("Green-Red")]
    GreenRed,

    /// <summary> Blue-Yellow chrominance component. Range is color-space-defined. </summary>
    /// <seealso cref="V"/>
    [Name("b")]
    [Tooltip("Blue-Yellow")]
    BlueYellow,
}
