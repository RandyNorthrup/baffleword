// <copyright file="BossLootEntry.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade.Json;

/// <summary>
/// What a boss's first defeat pays, as the catalog writes it.
/// </summary>
internal sealed record BossLootEntry
{
    /// <summary>Gets the coins.</summary>
    public int Coins { get; init; }

    /// <summary>Gets the Extra Lives added to the bank.</summary>
    public int ExtraLives { get; init; }
}
