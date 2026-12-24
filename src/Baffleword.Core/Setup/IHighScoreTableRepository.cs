// <copyright file="IHighScoreTableRepository.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Setup;

using Baffleword.Core.Models;

/// <summary>
/// Stores high scores per table (<see cref="HighScoreTable"/>: board, play style and variants).
/// </summary>
/// <remarks>
/// The members mirror the data layer's setup-aware high-score repository, so an adapter only maps
/// <see cref="HighScoreTable"/> to the data layer's key.
/// </remarks>
public interface IHighScoreTableRepository
{
    /// <summary>
    /// Adds a score to the table for its board (<see cref="HighScoreEntry.GameMode"/>), play style and variants,
    /// keeping only that table's best scores.
    /// </summary>
    /// <param name="entry">The score.</param>
    /// <param name="playStyle">The play style key (<see cref="GameSetup.PlayStyleKey"/>).</param>
    /// <param name="variants">The canonical variants key (<see cref="GameSetup.VariantsKey"/>).</param>
    /// <param name="seed">The board code of a seeded round, or <see langword="null"/> for a random board.</param>
    /// <returns>A task that completes when the score is stored.</returns>
    Task AddAsync(HighScoreEntry entry, string playStyle, string variants, string? seed);

    /// <summary>
    /// Gets a table's top scores, highest first.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="count">The maximum number of scores.</param>
    /// <returns>The top scores.</returns>
    Task<IReadOnlyList<HighScoreEntry>> GetTopAsync(HighScoreTable table, int count);

    /// <summary>
    /// Gets the lowest score in a table's top <paramref name="topN"/>.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="topN">The number of top places.</param>
    /// <returns>The lowest top score, or 0 while the table has fewer than <paramref name="topN"/> scores.</returns>
    Task<int> GetMinimumTopScoreAsync(HighScoreTable table, int topN);
}
