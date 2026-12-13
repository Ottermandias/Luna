namespace Luna;

/// <summary> Functions to convert between color spaces, and related utilities. </summary>
public static class ColorConverter
{
    private const float Epsilon = 1e-20f;

    /// <summary> White point of standard illuminant D50 (in <see cref="ColorSpace.XyzD50"/>). </summary>
    public static readonly Vector3 WhiteD50 = new(0.3457f / 0.3585f, 1.0f, (1.0f - 0.3457f - 0.3585f) / 0.3585f);

    /// <summary> White point of standard illuminant D65 (in <see cref="ColorSpace.XyzD65"/>). </summary>
    public static readonly Vector3 WhiteD65 = new(0.3127f / 0.3290f, 1.0f, (1.0f - 0.3127f - 0.3290f) / 0.3290f);

    private static readonly Matrix4x4 LinearRgbFromXyzD65Matrix = Transposed3x3(
        12831.0f / 3959.0f, -851781.0f / 878810.0f, 705.0f / 12673.0f,
        -329.0f / 214.0f,   1648619.0f / 878810.0f, -2585.0f / 12673.0f,
        -1974.0f / 3959.0f, 36519.0f / 878810.0f,   705.0f / 667.0f
    );

    private static readonly Matrix4x4 XyzD65FromLinearRgbMatrix = Transposed3x3(
        506752.0f / 1228815.0f, 87098.0f / 409605.0f,  7918.0f / 409605.0f,
        87881.0f / 245763.0f,   175762.0f / 245763.0f, 87881.0f / 737289.0f,
        12673.0f / 70218.0f,    12673.0f / 175545.0f,  1001167.0f / 1053270.0f
    );

    private static readonly Matrix4x4 XyzD50FromD65Matrix = Transposed3x3(
        1.0479297925449969f,   0.02962780877005599f,   -0.009243040646204504f,
        0.022946870601609652f, 0.9904344267538799f,    0.015055191490298152f,
        -0.05019226628920524f, -0.017073799063418826f, 0.7518742814281371f
    );

    private static readonly Matrix4x4 XyzD65FromD50Matrix = Transposed3x3(
        0.955473421488075f,    -0.0283697093338637f,  0.012314014864481998f,
        -0.02309845494876471f, 1.0099953980813041f,   -0.020507649298898964f,
        0.06325924320057072f,  0.021041441191917323f, 1.330365926242124f
    );

    private static readonly Matrix4x4 LinearRgbFromXyzD50Matrix = LinearRgbFromXyzD65Matrix * XyzD65FromD50Matrix;

    private static readonly Matrix4x4 XyzD50FromLinearRgbMatrix = XyzD50FromD65Matrix * XyzD65FromLinearRgbMatrix;

    private static readonly Matrix4x4 Lms3FromLinearRgbMatrix = Transposed3x3(
        0.4122214708f, 0.2119034982f, 0.0883024619f,
        0.5363325363f, 0.6806995451f, 0.2817188376f,
        0.0514459929f, 0.1073969566f, 0.6299787005f
    );

    private static readonly Matrix4x4 LinearRgbFromLms3Matrix = Transposed3x3(
        4.0767416621f,  -1.2684380046f, -0.0041960863f,
        -3.3077115913f, 2.6097574011f,  -0.7034186147f,
        0.2309699292f,  -0.3413193965f, 1.7076147010f
    );

    private static readonly Matrix4x4 OklabFromLmsMatrix = Transposed3x3(
        0.2104542553f,  1.9779984951f,  0.0259040371f,
        0.7936177850f,  -2.4285922050f, 0.7827717662f,
        -0.0040720468f, 0.4505937099f,  -0.8086757660f
    );

    private static readonly Matrix4x4 LmsFromOklabMatrix = Transposed3x3(
        1.0f,          1.0f,           1.0f,
        0.3963377774f, -0.1055613458f, -0.0894841775f,
        0.2158037573f, -0.0638541728f, -1.2914855480f
    );

    private static Matrix4x4 Transposed3x3(float a, float b, float c, float d, float e, float f, float g, float h, float i)
        => new(a, d, g, 0.0f, b, e, h, 0.0f, c, f, i, 0.0f, 0.0f, 0.0f, 0.0f, 1.0f);

    private static Vector4 CartesianPremultiply(Vector4 cartesian)
        => new(cartesian.AsVector3() * cartesian.W, cartesian.W);

    private static Vector4 CartesianUnpremultiply(Vector4 cartesian)
        => new(cartesian.AsVector3() / (cartesian.W + Epsilon), cartesian.W);

    private static Vector4 HsvPremultiply(Vector4 hsv)
    {
        var premulV = hsv.Z * hsv.W;
        var premulS = hsv.Y * premulV;
        return new(hsv.X * premulS, premulS, premulV, hsv.W);
    }

    private static Vector4 HsvUnpremultiply(Vector4 hsv)
        => new(hsv.X / (hsv.Y + Epsilon), hsv.Y / (hsv.Z + Epsilon), hsv.Z / (hsv.W + Epsilon), hsv.W);

    private static Vector4 HslPremultiply(Vector4 hsl)
    {
        var premulL = hsl.Z * hsl.W;
        var premulS = hsl.Y * MathF.Min(premulL, hsl.W - premulL) * 2.0f;
        return new(hsl.X * premulS, premulS, premulL, hsl.W);
    }

    private static Vector4 HslUnpremultiply(Vector4 hsl)
        => new(hsl.X / (hsl.Y + Epsilon), hsl.Y / (MathF.Min(hsl.Z, hsl.W - hsl.Z) * 2.0f + Epsilon), hsl.Z / (hsl.W + Epsilon), hsl.W);

    private static Vector4 HwbPremultiply(Vector4 hwb)
    {
        var premulW = hwb.Y * hwb.W;
        var premulB = hwb.Z * hwb.W;
        return new(hwb.X * MathF.Max(0.0f, hwb.W - premulW - premulB), premulW, premulB, hwb.W);
    }

    private static Vector4 HwbUnpremultiply(Vector4 hwb)
        => new(hwb.X / MathF.Max(Epsilon, hwb.W - hwb.Y - hwb.Z), hwb.Y / (hwb.W + Epsilon), hwb.Z / (hwb.W + Epsilon), hwb.W);

    private static Vector4 CylindricalPremultiply(Vector4 cylindrical)
    {
        var premulLC = cylindrical.AsVector2() * cylindrical.W;
        return new(premulLC, cylindrical.Z * premulLC.Y, cylindrical.W);
    }

    private static Vector4 CylindricalUnpremultiply(Vector4 cylindrical)
        => new(cylindrical.AsVector2() / (cylindrical.W + Epsilon), cylindrical.Z / (cylindrical.Y + Epsilon), cylindrical.W);

    private static Vector4 CartesianFromCylindrical(Vector4 cylindrical)
        => cylindrical with
        {
            Y = cylindrical.Y * MathF.Cos(cylindrical.Z),
            Z = cylindrical.Y * MathF.Sin(cylindrical.Z),
        };

    private static Vector4 CylindricalFromCartesian(Vector4 cartesian)
        => cartesian is { Y: 0.0f, Z: 0.0f }
            ? cartesian
            : cartesian with
            {
                Y = MathF.Sqrt(cartesian.Y * cartesian.Y + cartesian.Z * cartesian.Z),
                Z = MathF.Atan2(cartesian.Z, cartesian.Y),
            };

    private static Vector3 RgbFromHue(float hue)
    {
        hue /= MathF.Tau;
        return new(Channel(hue + 1.0f), Channel(hue + (2.0f / 3.0f)), Channel(hue + (1.0f / 3.0f)));

        static float Channel(float hue)
        {
            return Math.Clamp(MathF.Abs(hue % 1.0f * 6.0f - 3.0f) - 1.0f, 0.0f, 1.0f);
        }
    }

    private static Vector4 RgbFromHsv(Vector4 hsv)
        => new(hsv.Z * Vector3.Lerp(Vector3.One, RgbFromHue(hsv.X), hsv.Y), hsv.W);

    private static Vector4 HsvFromRgb(Vector4 rgb)
    {
        var p = rgb.Y < rgb.Z ? new Vector4(rgb.Z, rgb.Y, -1.0f, 2.0f / 3.0f) : new Vector4(rgb.Y, rgb.Z, 0.0f, -1.0f / 3.0f);
        var q = rgb.X < p.X
            ? p with
            {
                Z = p.W,
                W = rgb.X,
            }
            : new Vector4(rgb.X, p.Y, p.Z, p.X);

        var d = q.X - MathF.Min(q.W, q.Y);
        return new(MathF.Abs(q.Z + (q.W - q.Y) / (6.0f * d + Epsilon)) * MathF.Tau, d / (q.X + Epsilon), q.X, rgb.W);
    }

    private static Vector4 RgbFromHsl(Vector4 hsl)
    {
        var chroma = (1.0f - MathF.Abs(hsl.Z * 2.0f - 1.0f)) * hsl.Y;
        return new(RgbFromHue(hsl.X) * chroma + new Vector3(hsl.Z - chroma * 0.5f), hsl.W);
    }

    private static Vector4 HslFromHsv(Vector4 hsv)
    {
        var l = hsv.Z * (1.0f - hsv.Y * 0.5f);
        return hsv with
        {
            Y = (hsv.Z - l) / (MathF.Min(l, 1.0f - l) + Epsilon),
            Z = l,
        };
    }

    private static Vector4 HsvFromHsl(Vector4 hsl)
    {
        var v = hsl.Z + hsl.Y * MathF.Min(hsl.Z, 1.0f - hsl.Z);
        return hsl with
        {
            Y = 2.0f * (1.0f - hsl.Z / (v + Epsilon)),
            Z = v,
        };
    }

    private static Vector4 HwbFromHsv(Vector4 hsv)
        => hsv with
        {
            Y = (1.0f - hsv.Y) * hsv.Z,
            Z = 1.0f - hsv.Z,
        };

    private static Vector4 HsvFromHwb(Vector4 hwb)
    {
        var wbScale = 1.0f / MathF.Max(1.0f, hwb.Y + hwb.Z);
        var v       = 1.0f - hwb.Z * wbScale;
        return hwb with
        {
            Y = 1.0f - (hwb.Y * wbScale) / v,
            Z = v,
        };
    }

    private static Vector4 LinearRgbFromRgb(Vector4 rgb)
    {
        return new(Channel(rgb.X), Channel(rgb.Y), Channel(rgb.Z), rgb.W);

        static float Channel(float value)
        {
            var abs = MathF.Abs(value);
            return MathF.CopySign(abs <= 0.04045f ? abs / 12.92f : MathF.Pow((abs + 0.055f) / 1.055f, 2.4f), value);
        }
    }

    private static Vector4 RgbFromLinearRgb(Vector4 rgb)
    {
        return new(Channel(rgb.X), Channel(rgb.Y), Channel(rgb.Z), rgb.W);

        static float Channel(float value)
        {
            var abs = MathF.Abs(value);
            return MathF.CopySign(abs <= 0.0031308f ? abs * 12.92f : 1.055f * MathF.Pow(abs, 1.0f / 2.4f) - 0.055f, value);
        }
    }

    private static Vector4 CieLabFromXyz(Vector4 xyz, Vector3 white)
    {
        var xyzVec3 = xyz.AsVector3() / white;
        var v   = new Vector3(Delinearize(xyzVec3.X), Delinearize(xyzVec3.Y), Delinearize(xyzVec3.Z));
        return new(v.Y * 1.16f - 0.16f, (v.X - v.Y) * 5.0f, (v.Y - v.Z) * 2.0f, xyz.W);

        static float Delinearize(float value)
        {
            return value <= 216.0f / 24389.0f ? value * (841.0f / 108.0f) + 4.0f / 29.0f : MathF.Cbrt(value);
        }
    }

    private static Vector4 XyzFromCieLab(Vector4 cieLab, Vector3 white)
    {
        var y   = cieLab.X / 1.16f + 0.16f / 1.16f;
        var xyz = new Vector3(Linearize(cieLab.Y / 5.0f + y), Linearize(y), Linearize(y - cieLab.Z / 2.0f));

        return new(white * xyz, cieLab.W);

        static float Linearize(float value)
        {
            return value <= 6.0f / 29.0f ? value * (108.0f / 841.0f) - 432.0f / 24389.0f : value * value * value;
        }
    }

    private static Vector4 CieLuvFromXyzD65(Vector4 xyzD65)
    {
        var l = xyzD65.Y <= 216.0f / 24389.0f ? xyzD65.Y * (243.89f / 27.0f) : MathF.Cbrt(xyzD65.Y) * 1.16f - 0.16f;
        var uvPrime = new Vector2(xyzD65.X, xyzD65.Y)
          * new Vector2(4.0f,               9.0f)
          / (Vector3.Dot(xyzD65.AsVector3(), new(1.0f, 15.0f, 3.0f)) + Epsilon);
        var uvStar = 13.0f * l * (uvPrime - new Vector2(0.19783f, 0.46832f));
        return new(l, uvStar.X, uvStar.Y, xyzD65.W);
    }

    private static Vector4 XyzD65FromCieLuv(Vector4 cieLuv)
    {
        var uvPrime = new Vector2(cieLuv.Y, cieLuv.Z) / (cieLuv.X + Epsilon) / 13.0f + new Vector2(0.19783f, 0.46832f);
        var v       = cieLuv.X / 1.16f + 0.16f / 1.16f;
        var y       = cieLuv.X > 0.08f ? v * v * v : cieLuv.X * (27.0f / 243.89f);
        var xz      = new Vector2(9.0f * uvPrime.X, Vector3.Dot(new(uvPrime, 1.0f), new(-3.0f, -20.0f, 12.0f))) * (y * 0.25f / uvPrime.Y);
        return new(xz.X, y, xz.Y, cieLuv.W);
    }

    private static Vector4 OklabFromLinearRgb(Vector4 rgb)
    {
        var lms3 = Vector4.Transform(rgb, Lms3FromLinearRgbMatrix);
        var lms  = new Vector4(MathF.Cbrt(lms3.X), MathF.Cbrt(lms3.Y), MathF.Cbrt(lms3.Z), lms3.W);
        return Vector4.Transform(lms, OklabFromLmsMatrix);
    }

    private static Vector4 LinearRgbFromOklab(Vector4 oklab)
    {
        var lms     = Vector4.Transform(oklab, LmsFromOklabMatrix);
        var lmsVec3 = lms.AsVector3();
        var lms3    = new Vector4(lmsVec3 * lmsVec3 * lmsVec3, lms.W);
        return Vector4.Transform(lms3, LinearRgbFromLms3Matrix);
    }

    private static Vector4 Premultiply(Vector4 color, ColorSpace space)
        => (space & ColorSpace.ShapeMask) switch
        {
            ColorSpace.Cartesian   => CartesianPremultiply(color),
            ColorSpace.Cylindrical => CylindricalPremultiply(color),
            ColorSpace.Hsv         => HsvPremultiply(color),
            ColorSpace.Hsl         => HslPremultiply(color),
            ColorSpace.Hwb         => HwbPremultiply(color),
            _                      => throw new ArgumentException(null, nameof(space)),
        };

    private static Vector4 Unpremultiply(Vector4 color, ColorSpace space)
        => (space & ColorSpace.ShapeMask) switch
        {
            ColorSpace.Cartesian   => CartesianUnpremultiply(color),
            ColorSpace.Cylindrical => CylindricalUnpremultiply(color),
            ColorSpace.Hsv         => HsvUnpremultiply(color),
            ColorSpace.Hsl         => HslUnpremultiply(color),
            ColorSpace.Hwb         => HwbUnpremultiply(color),
            _                      => throw new ArgumentException(null, nameof(space)),
        };

    private static Vector4 ConvertTransform(Vector4 color, ColorSpace fromSpace, ColorSpace toSpace)
    {
        fromSpace &= ColorSpace.TransformMask;
        toSpace   &= ColorSpace.TransformMask;

        if (toSpace == fromSpace)
            return color;

        return (fromSpace, toSpace) switch
        {
            (ColorSpace.Rgb, ColorSpace.LinearRgb) => LinearRgbFromRgb(color),
            (ColorSpace.Rgb, ColorSpace.XyzD65)    => Vector4.Transform(LinearRgbFromRgb(color), XyzD65FromLinearRgbMatrix),
            (ColorSpace.Rgb, ColorSpace.XyzD50)    => Vector4.Transform(LinearRgbFromRgb(color), XyzD50FromLinearRgbMatrix),
            (ColorSpace.Rgb, ColorSpace.CieLuv)    => CieLuvFromXyzD65(Vector4.Transform(LinearRgbFromRgb(color), XyzD65FromLinearRgbMatrix)),
            (ColorSpace.Rgb, ColorSpace.CieLabD65) => CieLabFromXyz(Vector4.Transform(LinearRgbFromRgb(color), XyzD65FromLinearRgbMatrix),
                WhiteD65),
            (ColorSpace.Rgb, ColorSpace.CieLabD50) => CieLabFromXyz(Vector4.Transform(LinearRgbFromRgb(color), XyzD50FromLinearRgbMatrix),
                WhiteD50),
            (ColorSpace.Rgb, ColorSpace.Oklab) => OklabFromLinearRgb(LinearRgbFromRgb(color)),

            (ColorSpace.LinearRgb, ColorSpace.Rgb)       => RgbFromLinearRgb(color),
            (ColorSpace.LinearRgb, ColorSpace.XyzD65)    => Vector4.Transform(color, XyzD65FromLinearRgbMatrix),
            (ColorSpace.LinearRgb, ColorSpace.XyzD50)    => Vector4.Transform(color, XyzD50FromLinearRgbMatrix),
            (ColorSpace.LinearRgb, ColorSpace.CieLuv)    => CieLuvFromXyzD65(Vector4.Transform(color, XyzD65FromLinearRgbMatrix)),
            (ColorSpace.LinearRgb, ColorSpace.CieLabD65) => CieLabFromXyz(Vector4.Transform(color,    XyzD65FromLinearRgbMatrix), WhiteD65),
            (ColorSpace.LinearRgb, ColorSpace.CieLabD50) => CieLabFromXyz(Vector4.Transform(color,    XyzD50FromLinearRgbMatrix), WhiteD50),
            (ColorSpace.LinearRgb, ColorSpace.Oklab)     => OklabFromLinearRgb(color),

            (ColorSpace.XyzD65, ColorSpace.Rgb)       => RgbFromLinearRgb(Vector4.Transform(color, LinearRgbFromXyzD65Matrix)),
            (ColorSpace.XyzD65, ColorSpace.LinearRgb) => Vector4.Transform(color, LinearRgbFromXyzD65Matrix),
            (ColorSpace.XyzD65, ColorSpace.XyzD50)    => Vector4.Transform(color, XyzD50FromD65Matrix),
            (ColorSpace.XyzD65, ColorSpace.CieLuv)    => CieLuvFromXyzD65(color),
            (ColorSpace.XyzD65, ColorSpace.CieLabD65) => CieLabFromXyz(color,                                              WhiteD65),
            (ColorSpace.XyzD65, ColorSpace.CieLabD50) => CieLabFromXyz(Vector4.Transform(color,      XyzD50FromD65Matrix), WhiteD50),
            (ColorSpace.XyzD65, ColorSpace.Oklab)     => OklabFromLinearRgb(Vector4.Transform(color, LinearRgbFromXyzD65Matrix)),

            (ColorSpace.XyzD50, ColorSpace.Rgb)       => RgbFromLinearRgb(Vector4.Transform(color, LinearRgbFromXyzD50Matrix)),
            (ColorSpace.XyzD50, ColorSpace.LinearRgb) => Vector4.Transform(color, LinearRgbFromXyzD50Matrix),
            (ColorSpace.XyzD50, ColorSpace.XyzD65)    => Vector4.Transform(color, XyzD65FromD50Matrix),
            (ColorSpace.XyzD50, ColorSpace.CieLuv)    => CieLuvFromXyzD65(Vector4.Transform(color, XyzD65FromD50Matrix)),
            (ColorSpace.XyzD50, ColorSpace.CieLabD65) => CieLabFromXyz(Vector4.Transform(color,    XyzD65FromD50Matrix), WhiteD65),
            (ColorSpace.XyzD50, ColorSpace.CieLabD50) => CieLabFromXyz(color,                                            WhiteD50),
            (ColorSpace.XyzD50, ColorSpace.Oklab)     => OklabFromLinearRgb(Vector4.Transform(color, LinearRgbFromXyzD50Matrix)),

            (ColorSpace.CieLuv, ColorSpace.Rgb) => RgbFromLinearRgb(Vector4.Transform(XyzD65FromCieLuv(color), LinearRgbFromXyzD65Matrix)),
            (ColorSpace.CieLuv, ColorSpace.LinearRgb) => Vector4.Transform(XyzD65FromCieLuv(color), LinearRgbFromXyzD65Matrix),
            (ColorSpace.CieLuv, ColorSpace.XyzD65) => XyzD65FromCieLuv(color),
            (ColorSpace.CieLuv, ColorSpace.XyzD50) => Vector4.Transform(XyzD65FromCieLuv(color), XyzD50FromD65Matrix),
            (ColorSpace.CieLuv, ColorSpace.CieLabD65) => CieLabFromXyz(XyzD65FromCieLuv(color), WhiteD65),
            (ColorSpace.CieLuv, ColorSpace.CieLabD50) => CieLabFromXyz(Vector4.Transform(XyzD65FromCieLuv(color), XyzD50FromD65Matrix),
                WhiteD50),
            (ColorSpace.CieLuv, ColorSpace.Oklab) => OklabFromLinearRgb(Vector4.Transform(XyzD65FromCieLuv(color), LinearRgbFromXyzD65Matrix)),

            (ColorSpace.CieLabD65, ColorSpace.Rgb) => RgbFromLinearRgb(Vector4.Transform(XyzFromCieLab(color, WhiteD65),
                LinearRgbFromXyzD65Matrix)),
            (ColorSpace.CieLabD65, ColorSpace.LinearRgb) => Vector4.Transform(XyzFromCieLab(color, WhiteD65), LinearRgbFromXyzD65Matrix),
            (ColorSpace.CieLabD65, ColorSpace.XyzD65)    => XyzFromCieLab(color, WhiteD65),
            (ColorSpace.CieLabD65, ColorSpace.XyzD50)    => Vector4.Transform(XyzFromCieLab(color, WhiteD65), XyzD50FromD65Matrix),
            (ColorSpace.CieLabD65, ColorSpace.CieLuv)    => CieLuvFromXyzD65(XyzFromCieLab(color,  WhiteD65)),
            (ColorSpace.CieLabD65, ColorSpace.CieLabD50) => CieLabFromXyz(
                Vector4.Transform(XyzFromCieLab(color, WhiteD65), XyzD50FromD65Matrix), WhiteD50),
            (ColorSpace.CieLabD65, ColorSpace.Oklab) => OklabFromLinearRgb(Vector4.Transform(XyzFromCieLab(color, WhiteD65),
                LinearRgbFromXyzD65Matrix)),

            (ColorSpace.CieLabD50, ColorSpace.Rgb) => RgbFromLinearRgb(Vector4.Transform(XyzFromCieLab(color, WhiteD50),
                LinearRgbFromXyzD50Matrix)),
            (ColorSpace.CieLabD50, ColorSpace.LinearRgb) => Vector4.Transform(XyzFromCieLab(color, WhiteD50), LinearRgbFromXyzD50Matrix),
            (ColorSpace.CieLabD50, ColorSpace.XyzD65)    => Vector4.Transform(XyzFromCieLab(color, WhiteD50), XyzD65FromD50Matrix),
            (ColorSpace.CieLabD50, ColorSpace.XyzD50)    => XyzFromCieLab(color, WhiteD50),
            (ColorSpace.CieLabD50, ColorSpace.CieLuv) => CieLuvFromXyzD65(
                Vector4.Transform(XyzFromCieLab(color, WhiteD50), XyzD65FromD50Matrix)),
            (ColorSpace.CieLabD50, ColorSpace.CieLabD65) => CieLabFromXyz(
                Vector4.Transform(XyzFromCieLab(color, WhiteD50), XyzD65FromD50Matrix), WhiteD65),
            (ColorSpace.CieLabD50, ColorSpace.Oklab) => OklabFromLinearRgb(Vector4.Transform(XyzFromCieLab(color, WhiteD50),
                LinearRgbFromXyzD50Matrix)),

            (ColorSpace.Oklab, ColorSpace.Rgb) => RgbFromLinearRgb(LinearRgbFromOklab(color)),
            (ColorSpace.Oklab, ColorSpace.LinearRgb) => LinearRgbFromOklab(color),
            (ColorSpace.Oklab, ColorSpace.XyzD65) => Vector4.Transform(LinearRgbFromOklab(color), XyzD65FromLinearRgbMatrix),
            (ColorSpace.Oklab, ColorSpace.XyzD50) => Vector4.Transform(LinearRgbFromOklab(color), XyzD50FromLinearRgbMatrix),
            (ColorSpace.Oklab, ColorSpace.CieLuv) => CieLuvFromXyzD65(Vector4.Transform(LinearRgbFromOklab(color), XyzD65FromLinearRgbMatrix)),
            (ColorSpace.Oklab, ColorSpace.CieLabD65) => CieLabFromXyz(Vector4.Transform(LinearRgbFromOklab(color), XyzD65FromLinearRgbMatrix),
                WhiteD65),
            (ColorSpace.Oklab, ColorSpace.CieLabD50) => CieLabFromXyz(Vector4.Transform(LinearRgbFromOklab(color), XyzD50FromLinearRgbMatrix),
                WhiteD50),

            (ColorSpace.Rgb or ColorSpace.LinearRgb or ColorSpace.XyzD65 or ColorSpace.XyzD50 or ColorSpace.CieLuv or ColorSpace.CieLabD65
                or ColorSpace.CieLabD50 or ColorSpace.Oklab, _) => throw new ArgumentException(null, nameof(toSpace)),

            _ => throw new ArgumentException(null, nameof(fromSpace)),
        };
    }

    private static Vector4 ConvertShape(Vector4 color, ColorSpace fromSpace, ColorSpace toSpace)
    {
        fromSpace &= ColorSpace.ShapeMask;
        toSpace   &= ColorSpace.ShapeMask;

        if (toSpace == fromSpace)
            return color;

        return (fromSpace, toSpace) switch
        {
            (ColorSpace.Cartesian, ColorSpace.Cylindrical) => CylindricalFromCartesian(color),
            (ColorSpace.Cartesian, ColorSpace.Hsv)         => HsvFromRgb(color),
            (ColorSpace.Cartesian, ColorSpace.Hsl)         => HslFromHsv(HsvFromRgb(color)),
            (ColorSpace.Cartesian, ColorSpace.Hwb)         => HwbFromHsv(HsvFromRgb(color)),

            (ColorSpace.Cylindrical, ColorSpace.Cartesian) => CartesianFromCylindrical(color),

            (ColorSpace.Hsv, ColorSpace.Cartesian) => RgbFromHsv(color),
            (ColorSpace.Hsv, ColorSpace.Hsl)       => HslFromHsv(color),
            (ColorSpace.Hsv, ColorSpace.Hwb)       => HwbFromHsv(color),

            (ColorSpace.Hsl, ColorSpace.Cartesian) => RgbFromHsl(color),
            (ColorSpace.Hsl, ColorSpace.Hsv)       => HsvFromHsl(color),
            (ColorSpace.Hsl, ColorSpace.Hwb)       => HwbFromHsv(HsvFromHsl(color)),

            (ColorSpace.Hwb, ColorSpace.Cartesian) => RgbFromHsv(HsvFromHwb(color)),
            (ColorSpace.Hwb, ColorSpace.Hsv)       => HsvFromHwb(color),
            (ColorSpace.Hwb, ColorSpace.Hsl)       => HslFromHsv(HsvFromHwb(color)),

            // Those conversions are nonsensical.
            // Cylindrical (LCh) spaces are transforms for Luv/Lab spaces, while H* spaces are transforms for RGB.
            // Transforming, for example, HSV to Oklch, shall go through RGB, Linear RGB, then Oklab as intermediate steps.
            (ColorSpace.Cylindrical, ColorSpace.Hsv or ColorSpace.Hsl or ColorSpace.Hwb) => throw new NotSupportedException(),
            (ColorSpace.Hsv or ColorSpace.Hsl or ColorSpace.Hwb, ColorSpace.Cylindrical) => throw new NotSupportedException(),

            (ColorSpace.Cartesian or ColorSpace.Cylindrical or ColorSpace.Hsv or ColorSpace.Hsl or ColorSpace.Hwb, _) =>
                throw new ArgumentException(null, nameof(toSpace)),

            _ => throw new ArgumentException(null, nameof(fromSpace)),
        };
    }

    /// <summary> Converts a color between supported color spaces. </summary>
    /// <param name="color"> A color. </param>
    /// <param name="fromSpace"> The space <paramref name="color"/> is in. </param>
    /// <param name="toSpace"> The desired space. </param>
    /// <returns> The converted color. </returns>
    /// <remarks>
    ///   The alpha component (<see cref="Vector4.W"/>) will always be left unchanged,
    ///   though it may be used for premultiplication of the other components.
    /// </remarks>
    public static Vector4 Convert(Vector4 color, ColorSpace fromSpace, ColorSpace toSpace)
    {
        if (toSpace == fromSpace)
            return color;

        if ((fromSpace & ColorSpace.Premultiplied) is ColorSpace.Premultiplied)
            color = Unpremultiply(color, fromSpace);

        if ((toSpace & ColorSpace.TransformMask) != (fromSpace & ColorSpace.TransformMask))
        {
            color = ConvertShape(color, fromSpace, ColorSpace.Cartesian);
            color = ConvertTransform(color, fromSpace, toSpace);
            color = ConvertShape(color, ColorSpace.Cartesian, toSpace);
        }
        else if ((toSpace & ColorSpace.ShapeMask) != (fromSpace & ColorSpace.ShapeMask))
        {
            color = ConvertShape(color, fromSpace, toSpace);
        }

        return (toSpace & ColorSpace.Premultiplied) is ColorSpace.Premultiplied
            ? Premultiply(color, toSpace)
            : color;
    }

    /// <summary> Extension methods for <see cref="ColorSpace"/>. </summary>
    /// <param name="space"> The color space. </param>
    extension(ColorSpace space)
    {
        /// <summary> Opaque black in the designated color space. </summary>
        public Vector4 Black
            => (space & ColorSpace.ShapeMask) is ColorSpace.Hwb ? new Vector4(0.0f, 0.0f, 1.0f, 1.0f) : Vector4.UnitW;

        /// <summary> Opaque white in the designated color space. </summary>
        public Vector4 White
            => (space & ~ColorSpace.Premultiplied) switch
            {
                ColorSpace.Rgb or ColorSpace.LinearRgb => Vector4.One,
                ColorSpace.Hsv or ColorSpace.Hsl       => new Vector4(0.0f,     0.0f, 1.0f, 1.0f),
                ColorSpace.Hwb                         => new Vector4(0.0f,     1.0f, 0.0f, 1.0f),
                ColorSpace.XyzD65                      => new Vector4(WhiteD65, 1.0f),
                ColorSpace.XyzD50                      => new Vector4(WhiteD50, 1.0f),
                ColorSpace.CieLuv or ColorSpace.CieLchuv or ColorSpace.CieLabD65 or ColorSpace.CieLchD65 or ColorSpace.CieLabD50
                    or ColorSpace.CieLchD50 or ColorSpace.Oklab or ColorSpace.Oklch => new Vector4(1.0f, 0.0f, 0.0f, 1.0f),
                _ => throw new ArgumentException(),
            };

        /// <summary> Suggested lower bound for each component in the designated color space, for user interfaces. </summary>
        /// <remarks>
        ///   Those are not always hard bounds, and users should not be prevented from forcing values to go below,
        ///   especially in HDR scenarios.
        /// </remarks>
        public Vector4 UiMinimum
            => (space & ~ColorSpace.Premultiplied) switch
            {
                ColorSpace.Rgb or ColorSpace.LinearRgb or ColorSpace.Hsv or ColorSpace.Hsl or ColorSpace.Hwb or ColorSpace.XyzD65
                    or ColorSpace.XyzD50 or ColorSpace.CieLchuv or ColorSpace.CieLchD65 or ColorSpace.CieLchD50
                    or ColorSpace.Oklch => Vector4.Zero,
                ColorSpace.CieLuv                            => new Vector4(0.0f, -2.15f, -2.15f, 0.0f),
                ColorSpace.CieLabD65 or ColorSpace.CieLabD50 => new Vector4(0.0f, -1.25f, -1.25f, 0.0f),
                ColorSpace.Oklab                             => new Vector4(0.0f, -0.4f,  -0.4f,  0.0f),
                _                                            => throw new ArgumentException(),
            };

        /// <summary> Suggested upper bound for each component in the designated color space, for user interfaces. </summary>
        /// <remarks>
        ///   Those are not always hard bounds, and users should not be prevented from forcing values to go above,
        ///   especially in HDR scenarios.
        /// </remarks>
        public Vector4 UiMaximum
            => (space & ~ColorSpace.Premultiplied) switch
            {
                ColorSpace.Rgb or ColorSpace.LinearRgb             => Vector4.One,
                ColorSpace.Hsv or ColorSpace.Hsl or ColorSpace.Hwb => new Vector4(MathF.Tau, 1.0f, 1.0f, 1.0f),
                ColorSpace.XyzD65                                  => new Vector4(WhiteD65,  1.0f),
                ColorSpace.XyzD50                                  => new Vector4(WhiteD50,  1.0f),
                ColorSpace.CieLuv                                  => new Vector4(1.0f,      2.15f, 2.15f,     1.0f),
                ColorSpace.CieLchuv                                => new Vector4(1.0f,      2.2f,  MathF.Tau, 1.0f),
                ColorSpace.CieLabD65 or ColorSpace.CieLabD50       => new Vector4(1.0f,      1.25f, 1.25f,     1.0f),
                ColorSpace.CieLchD65 or ColorSpace.CieLchD50       => new Vector4(1.0f,      1.5f,  MathF.Tau, 1.0f),
                ColorSpace.Oklab                                   => new Vector4(1.0f,      0.4f,  0.4f,      1.0f),
                ColorSpace.Oklch                                   => new Vector4(1.0f,      0.4f,  MathF.Tau, 1.0f),
                _                                                  => throw new ArgumentException(),
            };

        /// <summary> Identifiers of each component in the designated color space. </summary>
        /// <remarks> The W component is always <see cref="ColorComponent.Alpha"/>. </remarks>
        public (ColorComponent X, ColorComponent Y, ColorComponent Z, ColorComponent W) Components
            => (space & ~ColorSpace.Premultiplied) switch
            {
                ColorSpace.Rgb or ColorSpace.LinearRgb => (ColorComponent.Red, ColorComponent.Green, ColorComponent.Blue, ColorComponent.Alpha),
                ColorSpace.Hsv => (ColorComponent.Hue, ColorComponent.Saturation, ColorComponent.Value, ColorComponent.Alpha),
                ColorSpace.Hsl => (ColorComponent.Hue, ColorComponent.Saturation, ColorComponent.Lightness, ColorComponent.Alpha),
                ColorSpace.Hwb => (ColorComponent.Hue, ColorComponent.Whiteness, ColorComponent.Blackness, ColorComponent.Alpha),
                ColorSpace.XyzD65 or ColorSpace.XyzD50 => (ColorComponent.X, ColorComponent.Y, ColorComponent.Z, ColorComponent.Alpha),
                ColorSpace.CieLuv => (ColorComponent.Lightness, ColorComponent.U, ColorComponent.V, ColorComponent.Alpha),
                ColorSpace.CieLchuv or ColorSpace.CieLchD65 or ColorSpace.CieLchD50 or ColorSpace.Oklch => (ColorComponent.Lightness,
                    ColorComponent.Chroma, ColorComponent.Hue, ColorComponent.Alpha),
                ColorSpace.CieLabD65 or ColorSpace.CieLabD50 or ColorSpace.Oklab => (ColorComponent.Lightness, ColorComponent.GreenRed,
                    ColorComponent.BlueYellow, ColorComponent.Alpha),
                _ => throw new ArgumentException(),
            };

        /// <summary> Gets a list of the values of this enum designating well-known color spaces, excluding the mask and modifier values. </summary>
        public static IEnumerable<ColorSpace> WellKnownSpaces
            =>
            [
                ColorSpace.Rgb, ColorSpace.Hsv, ColorSpace.Hsl, ColorSpace.Hwb, ColorSpace.LinearRgb, ColorSpace.XyzD65, ColorSpace.XyzD50,
                ColorSpace.CieLuv, ColorSpace.CieLchuv, ColorSpace.CieLabD65, ColorSpace.CieLchD65, ColorSpace.CieLabD50, ColorSpace.CieLchD50,
                ColorSpace.Oklab, ColorSpace.Oklch,
            ];
    }
}
