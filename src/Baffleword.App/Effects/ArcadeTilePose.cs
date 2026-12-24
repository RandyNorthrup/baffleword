// <copyright file="ArcadeTilePose.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Effects;

/// <summary>
/// Where an Arcade tile is drawn at a moment of its motion, relative to where it rests.
/// </summary>
/// <param name="OffsetX">The sideways offset, in pixels.</param>
/// <param name="OffsetY">The vertical offset, in pixels (negative is up).</param>
/// <param name="Scale">The scale about the tile's center.</param>
/// <param name="Opacity">The whole tile's opacity.</param>
/// <param name="LetterOpacity">The letter's own opacity (a revealed wildcard's letter fades in).</param>
public readonly record struct ArcadeTilePose(double OffsetX, double OffsetY, double Scale, double Opacity, double LetterOpacity)
{
    /// <summary>Gets a tile at rest.</summary>
    public static ArcadeTilePose Rest { get; } = new(0, 0, 1, 1, 1);

    /// <summary>
    /// Composes this pose with another the tile plays at the same time: their offsets added, their scales and opacities
    /// multiplied, so a pose at rest leaves the other unchanged.
    /// </summary>
    /// <param name="other">The other pose.</param>
    /// <returns>The composed pose.</returns>
    public ArcadeTilePose With(ArcadeTilePose other) => new(
        OffsetX + other.OffsetX,
        OffsetY + other.OffsetY,
        Scale * other.Scale,
        Opacity * other.Opacity,
        LetterOpacity * other.LetterOpacity);
}
