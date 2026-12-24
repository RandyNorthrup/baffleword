// <copyright file="ChainBrokenEffect.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// A word broke a locked tile's chain; the tile stays on the board.
/// </summary>
/// <param name="Position">The tile's square.</param>
public sealed record ChainBrokenEffect(TilePosition Position) : ModifierEventEffect
{
    /// <inheritdoc/>
    public override TilePosition? Square => Position;
}
