// <copyright file="CoinModifier.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The Coin tile: a word traced through it earns coins (<see cref="TileTuning.CoinTileCoins"/>),
/// which count in the level's coins and fly to the coin counter. It reads as its own face and bursts like any used tile.
/// </summary>
public sealed class CoinModifier : TileModifier
{
    /// <summary>The Coin tile's id.</summary>
    public const string ModifierId = "coin";

    /// <summary>
    /// Initializes a new instance of the <see cref="CoinModifier"/> class.
    /// </summary>
    public CoinModifier()
        : base(ModifierId, ModifierKind.Bonus)
    {
    }

    /// <inheritdoc/>
    public override IReadOnlyList<ModifierEffect> OnUsed(ModifierContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return [new CoinsEffect(context.Tuning.Tiles.CoinTileCoins)];
    }
}
