// <copyright file="ClearModifierEffect.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// Takes the modifier off the tile at a square, leaving a plain tile with the same face.
/// </summary>
/// <param name="Position">The square.</param>
public sealed record ClearModifierEffect(TilePosition Position) : ModifierEffect
{
    /// <inheritdoc/>
    public override TilePosition? Square => Position;
}
