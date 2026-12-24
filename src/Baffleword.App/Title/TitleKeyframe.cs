// <copyright file="TitleKeyframe.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Title;

/// <summary>
/// Where a title prop is at one moment of its hint, relative to its rest: a turn and a squash about its base point, a
/// move (in shares of its box), and the strength of the soft glow behind it.
/// </summary>
/// <param name="Angle">The turn about the base point, in degrees (clockwise).</param>
/// <param name="OffsetX">The move across, as a share of the box's width.</param>
/// <param name="OffsetY">The move down (negative is up), as a share of the box's height.</param>
/// <param name="ScaleX">The width scale about the base point.</param>
/// <param name="ScaleY">The height scale about the base point.</param>
/// <param name="Glow">The glow's opacity, from 0 to 1.</param>
public readonly record struct TitleKeyframe(double Angle, double OffsetX, double OffsetY, double ScaleX, double ScaleY, double Glow)
{
    // Below this a turn, move or squash is invisible (a thousandth of a degree, of the box, of the scale).
    private const double Still = 1e-3;

    /// <summary>Gets the prop at rest: no turn, move, squash or glow.</summary>
    public static TitleKeyframe Rest { get; } = new(0, 0, 0, 1, 1, 0);

    /// <summary>Gets a value indicating whether the prop is visibly moved, squashed or turned.</summary>
    public bool Moves => Math.Abs(Angle) > Still || Math.Abs(OffsetX) > Still || Math.Abs(OffsetY) > Still
        || Math.Abs(ScaleX - 1) > Still || Math.Abs(ScaleY - 1) > Still;
}
