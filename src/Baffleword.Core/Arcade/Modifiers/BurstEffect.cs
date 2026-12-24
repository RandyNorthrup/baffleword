// <copyright file="BurstEffect.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// A tile that bursts with the word, as the word's own tiles do, and is replaced in its cascade: a defused bomb's plain
/// neighbors, a lightning chain's tiles, Ash crumbling beside a word.
/// </summary>
/// <param name="Position">The tile's square.</param>
public sealed record BurstEffect(TilePosition Position) : ModifierEffect
{
    /// <inheritdoc/>
    public override TilePosition? Square => Position;
}
