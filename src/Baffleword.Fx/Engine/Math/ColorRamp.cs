// <copyright file="ColorRamp.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// Color and alpha over normalized particle life, baked into a lookup table so evaluation per particle per frame is
/// a single array read. Immutable and shareable between threads.
/// </summary>
public sealed class ColorRamp
{
    private const int LutSize = 64;

    private readonly SKColor[] _lut = new SKColor[LutSize];

    /// <summary>
    /// Initializes a new instance of the <see cref="ColorRamp"/> class.
    /// </summary>
    /// <param name="stops">At least one stop, ordered by position.</param>
    public ColorRamp(params ReadOnlySpan<FxColorStop> stops)
    {
        if (stops.IsEmpty)
        {
            throw new ArgumentException("A color ramp needs at least one stop.", nameof(stops));
        }

        for (int i = 0; i < LutSize; i++)
        {
            _lut[i] = Evaluate(stops, i / (float)(LutSize - 1));
        }
    }

    /// <summary>
    /// Creates a ramp that fades in quickly, holds a color and fades out at the end of life.
    /// </summary>
    /// <param name="color">The color.</param>
    /// <param name="fadeOutStart">The normalized life at which the fade-out starts.</param>
    /// <returns>The ramp.</returns>
    public static ColorRamp Solid(SKColor color, float fadeOutStart) => new(
        new FxColorStop(0f, color.WithAlpha(0)),
        new FxColorStop(0.04f, color),
        new FxColorStop(fadeOutStart, color),
        new FxColorStop(1f, color.WithAlpha(0)));

    /// <summary>
    /// Returns the color at a normalized life.
    /// </summary>
    /// <param name="t">The normalized life; clamped to [0, 1].</param>
    /// <returns>The color.</returns>
    public SKColor At(float t) => _lut[(int)(Ease.Clamp01(t) * (LutSize - 1))];

    private static SKColor Evaluate(ReadOnlySpan<FxColorStop> stops, float t)
    {
        if (stops.Length == 1 || t <= stops[0].Position)
        {
            return stops[0].Color;
        }

        for (int k = 0; k < stops.Length - 1; k++)
        {
            FxColorStop from = stops[k];
            FxColorStop to = stops[k + 1];
            if (t <= to.Position)
            {
                float span = to.Position - from.Position;
                float u = span > 0f ? Ease.Clamp01((t - from.Position) / span) : 1f;
                return FxColors.Lerp(from.Color, to.Color, u);
            }
        }

        return stops[^1].Color;
    }
}
