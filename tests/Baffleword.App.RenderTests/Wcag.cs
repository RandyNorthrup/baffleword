// <copyright file="Wcag.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia.Media;

/// <summary>
/// WCAG 2.x relative luminance and contrast ratio.
/// </summary>
internal static class Wcag
{
    /// <summary>
    /// The minimum contrast ratio for normal-size text (WCAG 2.x level AA).
    /// </summary>
    public const double MinimumTextContrast = 4.5;

    /// <summary>
    /// The minimum contrast ratio for large text, 18.66 px bold or 24 px and up (WCAG 2.x level AA); board letters
    /// are bold and 16 to 24 px.
    /// </summary>
    public const double MinimumLargeTextContrast = 3.0;

    // Each channel value's linear light, worked out once: the pixel gates read millions of pixels.
    private static readonly double[] _linear = [.. Enumerable.Range(0, 256).Select(value => Linear((byte)value))];

    /// <summary>
    /// Computes the contrast ratio between two opaque colors.
    /// </summary>
    /// <param name="foreground">The text color.</param>
    /// <param name="background">The background color.</param>
    /// <returns>The ratio, from 1 to 21.</returns>
    public static double ContrastRatio(Color foreground, Color background)
    {
        double a = RelativeLuminance(foreground);
        double b = RelativeLuminance(background);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    /// <summary>
    /// Alpha-composites <paramref name="top"/> over an opaque <paramref name="bottom"/>.
    /// </summary>
    /// <param name="top">The upper color.</param>
    /// <param name="bottom">The opaque lower color.</param>
    /// <returns>The opaque result.</returns>
    public static Color Over(Color top, Color bottom)
    {
        double alpha = top.A / 255d;
        return Color.FromRgb(Blend(top.R, bottom.R), Blend(top.G, bottom.G), Blend(top.B, bottom.B));

        byte Blend(byte t, byte b) => (byte)Math.Round((t * alpha) + (b * (1 - alpha)));
    }

    /// <summary>
    /// Formats a color as #RRGGBB (or #AARRGGBB when translucent).
    /// </summary>
    /// <param name="color">The color.</param>
    /// <returns>The hex string.</returns>
    public static string Hex(Color color) => color.A == 255
        ? $"#{color.R:X2}{color.G:X2}{color.B:X2}"
        : $"#{color.A:X2}{color.R:X2}{color.G:X2}{color.B:X2}";

    private static double RelativeLuminance(Color color) =>
        (0.2126 * _linear[color.R]) + (0.7152 * _linear[color.G]) + (0.0722 * _linear[color.B]);

    private static double Linear(byte value)
    {
        double c = value / 255d;
        return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }
}
