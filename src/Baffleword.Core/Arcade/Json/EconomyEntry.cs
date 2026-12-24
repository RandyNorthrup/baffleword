// <copyright file="EconomyEntry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade.Json;

/// <summary>
/// The catalog's <c>economy</c> section, as written in <c>arcade.json</c>.
/// </summary>
internal sealed record EconomyEntry
{
    /// <summary>Gets the coins a new wallet holds.</summary>
    public int StartingCoins { get; init; }

    /// <summary>Gets the coins a cleared level earns per star.</summary>
    public int CoinsPerStar { get; init; }

    /// <summary>Gets the Endless points that earn one coin.</summary>
    public int EndlessPointsPerCoin { get; init; }

    /// <summary>Gets the most of one consumable the bank holds.</summary>
    public int StackCap { get; init; }

    /// <summary>Gets the consumable slots a level takes.</summary>
    public int LoadoutSlots { get; init; }

    /// <summary>Gets the shop's numbers.</summary>
    public ShopEntry? Shop { get; init; }

    /// <summary>Gets the consumables.</summary>
    public IReadOnlyList<ConsumableEntry>? Consumables { get; init; }

    /// <summary>Gets the Continue's Extra Life, sold in the shop beside the stock.</summary>
    public ConsumableEntry? ExtraLife { get; init; }

    /// <summary>Gets what a boss's first defeat pays.</summary>
    public BossLootEntry? BossLoot { get; init; }
}
