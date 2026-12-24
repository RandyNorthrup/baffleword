// <copyright file="IArcadeEconomyRepository.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// Saves the Arcade's economy (schema version 6): the wallet, the bank and the last loadout.
/// </summary>
public interface IArcadeEconomyRepository
{
    /// <summary>
    /// Loads the saved economy.
    /// </summary>
    /// <returns>The state, or <see langword="null"/> when nothing has been saved yet (a new player).</returns>
    Task<ArcadeEconomyState?> LoadAsync();

    /// <summary>
    /// Saves the economy, replacing what was saved, in one transaction.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <param name="savedAtUtc">When, in UTC.</param>
    /// <returns>A task that completes once it is saved.</returns>
    Task SaveAsync(ArcadeEconomyState state, DateTime savedAtUtc);
}
