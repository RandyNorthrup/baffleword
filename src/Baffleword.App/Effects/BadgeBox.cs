// <copyright file="BadgeBox.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Effects;

/// <summary>
/// The box at a tile's top-right corner that a badge's sheet plays in (<see cref="ArcadeTileArt.Badge"/>).
/// </summary>
/// <param name="Share">The box's side as a share of the tile's.</param>
/// <param name="Overhang">How far the box hangs past the tile's corner, up and right, as a share of its own side.</param>
public readonly record struct BadgeBox(double Share, double Overhang);
