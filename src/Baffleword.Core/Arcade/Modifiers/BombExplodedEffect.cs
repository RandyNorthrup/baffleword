// <copyright file="BombExplodedEffect.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// A bomb's fuse ran out and it exploded.
/// </summary>
/// <param name="Position">The bomb's square.</param>
/// <param name="ChainPosition">Its place in its chain of explosions: 1 for a bomb whose own fuse ran out, 2 for one its
/// blast set off, and so on.</param>
public sealed record BombExplodedEffect(TilePosition Position, int ChainPosition) : ModifierEventEffect
{
    /// <inheritdoc/>
    public override TilePosition? Square => Position;
}
