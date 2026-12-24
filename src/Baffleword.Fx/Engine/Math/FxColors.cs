// <copyright file="FxColors.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// Allocation-free color helpers.
/// </summary>
public static class FxColors
{
    /// <summary>
    /// Linearly interpolates every channel, including alpha.
    /// </summary>
    /// <param name="from">The color at <paramref name="t"/> = 0.</param>
    /// <param name="to">The color at <paramref name="t"/> = 1.</param>
    /// <param name="t">The interpolation factor in [0, 1].</param>
    /// <returns>The blended color.</returns>
    public static SKColor Lerp(SKColor from, SKColor to, float t) => new(
        Channel(from.Red, to.Red, t),
        Channel(from.Green, to.Green, t),
        Channel(from.Blue, to.Blue, t),
        Channel(from.Alpha, to.Alpha, t));

    /// <summary>
    /// Replaces the alpha channel with a normalized value.
    /// </summary>
    /// <param name="color">The color.</param>
    /// <param name="alpha">The alpha in [0, 1]; clamped.</param>
    /// <returns>The color with the new alpha.</returns>
    public static SKColor WithOpacity(SKColor color, float alpha) => color.WithAlpha(ToByte(alpha * 255f));

    /// <summary>
    /// Multiplies the color's alpha by a factor.
    /// </summary>
    /// <param name="color">The color.</param>
    /// <param name="factor">The factor in [0, 1]; clamped.</param>
    /// <returns>The faded color.</returns>
    public static SKColor Fade(SKColor color, float factor) => color.WithAlpha(ToByte(color.Alpha * factor));

    /// <summary>
    /// Scales the color channels (not alpha), for example to darken the back face of confetti.
    /// </summary>
    /// <param name="color">The color.</param>
    /// <param name="factor">The brightness factor; results are clamped.</param>
    /// <returns>The scaled color.</returns>
    public static SKColor Scale(SKColor color, float factor) => new(
        ToByte(color.Red * factor),
        ToByte(color.Green * factor),
        ToByte(color.Blue * factor),
        color.Alpha);

    /// <summary>
    /// Creates a color from 0xRRGGBB (opaque) or 0xAARRGGBB.
    /// </summary>
    /// <param name="argb">The packed value; values up to 0xFFFFFF are treated as opaque RGB.</param>
    /// <returns>The color.</returns>
    public static SKColor Hex(uint argb) => argb <= 0xFFFFFFu ? new SKColor(argb | 0xFF000000u) : new SKColor(argb);

    private static byte Channel(byte from, byte to, float t) => ToByte(from + ((to - from) * t));

    private static byte ToByte(float value) => (byte)Math.Clamp(value + 0.5f, 0f, 255f);
}
