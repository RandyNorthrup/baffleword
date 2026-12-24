// <copyright file="IArcadeRelicStore.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>Permanent keepsakes collected from roaming creatures.</summary>
public interface IArcadeRelicStore
{
    /// <summary>Raised after a new permanent style is crafted.</summary>
    event EventHandler? Crafted;

    /// <summary>Records one reward exactly once.</summary>
    /// <param name="eventId">Stable stage and encounter event id.</param>
    /// <param name="relic">Keepsake name.</param>
    /// <param name="amount">Amount actually earned.</param>
    /// <returns>The write.</returns>
    Task CollectAsync(string eventId, string relic, int amount);

    /// <summary>Reads the player's permanent collection.</summary>
    /// <returns>Quantities by keepsake.</returns>
    Task<IReadOnlyDictionary<string, int>> ReadAsync();

    /// <summary>Reads spendable keepsakes and purchased styles.</summary>
    /// <returns>The wardrobe inventory.</returns>
    Task<RelicInventory> InventoryAsync();

    /// <summary>Permanently crafts a style when its actual keepsake balance covers the cost.</summary>
    /// <param name="style">Catalog entry.</param>
    /// <returns>Whether the style is now owned.</returns>
    Task<bool> CraftAsync(ArcadeCosmetic style);
}
