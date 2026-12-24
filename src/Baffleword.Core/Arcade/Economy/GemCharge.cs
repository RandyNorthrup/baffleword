// <copyright file="GemCharge.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// Which consumable a Gem charges: one of those the bank can still take, in the catalog's order, picked by the Gem's
/// draw, so the same draw and bank always pick the same one.
/// </summary>
public static class GemCharge
{
    /// <summary>
    /// Picks the consumable a Gem charges.
    /// </summary>
    /// <param name="economy">The economy, whose consumables are the candidates in order.</param>
    /// <param name="bank">The bank; a full stack can't take one.</param>
    /// <param name="draw">The Gem's draw, from 0 (inclusive) to 1 (exclusive).</param>
    /// <returns>The consumable's id, or <see langword="null"/> when every stack is full.</returns>
    public static string? Pick(ArcadeEconomy economy, ConsumableBank bank, double draw)
    {
        ArgumentNullException.ThrowIfNull(economy);
        ArgumentNullException.ThrowIfNull(bank);
        string[] open = [.. economy.Consumables.Select(consumable => consumable.Id).Where(id => !bank.IsFull(id))];
        if (open.Length == 0)
        {
            return null;
        }

        int index = (int)Math.Floor(Math.Clamp(draw, 0d, 1d) * open.Length);
        return open[Math.Min(index, open.Length - 1)];
    }
}
