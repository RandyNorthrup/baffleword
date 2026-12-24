// <copyright file="ChangeFaceEffect.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// Turns the die of the tile at a square to another of its faces. A face the die does not have is refused, so a tile
/// always shows a real face of its die.
/// </summary>
/// <param name="Position">The square.</param>
/// <param name="Face">The new face, one of the die's six.</param>
public sealed record ChangeFaceEffect(TilePosition Position, string Face) : ModifierEffect
{
    /// <inheritdoc/>
    public override TilePosition? Square => Position;
}
