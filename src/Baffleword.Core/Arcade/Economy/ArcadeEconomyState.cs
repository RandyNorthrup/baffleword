// <copyright file="ArcadeEconomyState.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// The saved economy: the wallet, the bank and the last loadout.
/// </summary>
public sealed record ArcadeEconomyState
{
    /// <summary>Gets the coins held.</summary>
    public required int Coins { get; init; }

    /// <summary>Gets every coin earned.</summary>
    public long TotalEarned { get; init; }

    /// <summary>Gets every coin spent.</summary>
    public long TotalSpent { get; init; }

    /// <summary>Gets the bank's counts by consumable id; consumables it holds none of are left out.</summary>
    public IReadOnlyDictionary<string, int> Bank { get; init; } = new Dictionary<string, int>(StringComparer.Ordinal);

    /// <summary>Gets the last loadout: a consumable id per slot, or <see langword="null"/> for an empty slot.</summary>
    public IReadOnlyList<string?> Loadout { get; init; } = [];
}
