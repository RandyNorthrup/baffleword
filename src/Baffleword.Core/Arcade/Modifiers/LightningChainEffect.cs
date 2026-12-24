// <copyright file="LightningChainEffect.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// A charged lightning tile used in a valid word chained to the other tiles with its letter.
/// </summary>
/// <param name="Position">The lightning tile's square.</param>
/// <param name="Tiles">The tiles in the chain, the lightning tile included.</param>
public sealed record LightningChainEffect(TilePosition Position, int Tiles) : ModifierEventEffect
{
    /// <inheritdoc/>
    public override TilePosition? Square => Position;
}
