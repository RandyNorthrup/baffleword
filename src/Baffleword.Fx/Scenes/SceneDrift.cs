// <copyright file="SceneDrift.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Scenes;

/// <summary>
/// The slow parallax drift of a living scene: a gentle figure that never repeats quickly (periods of 23 s across and
/// 31 s up and down). Near parts of the picture move by the offset and far parts by its opposite.
/// </summary>
public static class SceneDrift
{
    /// <summary>The horizontal period in seconds.</summary>
    public const double HorizontalPeriod = 23.0;

    /// <summary>The vertical period in seconds.</summary>
    public const double VerticalPeriod = 31.0;

    /// <summary>The vertical swing as a share of the horizontal one.</summary>
    public const float VerticalShare = 0.6f;

    private const double VerticalPhase = 1.1;

    /// <summary>
    /// Gets the drift offset at a time.
    /// </summary>
    /// <param name="seconds">The time since the scene started.</param>
    /// <param name="amplitude">The largest horizontal offset, in pixels.</param>
    /// <returns>The offset of the nearest parts of the picture.</returns>
    public static FxPoint Offset(double seconds, float amplitude)
    {
        double x = Math.Sin(2 * Math.PI * seconds / HorizontalPeriod);
        double y = Math.Sin((2 * Math.PI * seconds / VerticalPeriod) + VerticalPhase);
        return new FxPoint((float)(amplitude * x), (float)(amplitude * VerticalShare * y));
    }
}
