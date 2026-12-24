// <copyright file="ConsumableLoadout.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The consumables a level takes into its hot-keyed slots (keys 1 to <see cref="ArcadeEconomy.LoadoutSlots"/>). A level
/// starts from the last loadout, keeping each remembered consumable the bank still holds in its slot, and fills the
/// empty slots with the other consumables the bank holds, in catalog order.
/// </summary>
public static class ConsumableLoadout
{
    /// <summary>
    /// Fills a level's slots.
    /// </summary>
    /// <param name="remembered">The last loadout: an id per slot, or <see langword="null"/> for an empty one.</param>
    /// <param name="bank">The bank.</param>
    /// <param name="economy">The economy.</param>
    /// <returns>A consumable id per slot (<see cref="ArcadeEconomy.LoadoutSlots"/> of them), or <see langword="null"/>
    /// where the bank has nothing more to put.</returns>
    public static IReadOnlyList<string?> Fill(IReadOnlyList<string?> remembered, ConsumableBank bank, ArcadeEconomy economy)
    {
        ArgumentNullException.ThrowIfNull(remembered);
        ArgumentNullException.ThrowIfNull(bank);
        ArgumentNullException.ThrowIfNull(economy);
        string?[] slots = new string?[economy.LoadoutSlots];
        var placed = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < slots.Length && i < remembered.Count; i++)
        {
            if (remembered[i] is { } id && economy.TryFind(id, out _) && bank.CountOf(id) > 0 && placed.Add(id))
            {
                slots[i] = id;
            }
        }

        using IEnumerator<ConsumableDefinition> spare = economy.Consumables
            .Where(consumable => bank.CountOf(consumable.Id) > 0 && !placed.Contains(consumable.Id))
            .GetEnumerator();
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] is null && spare.MoveNext())
            {
                slots[i] = spare.Current.Id;
            }
        }

        return slots;
    }
}
