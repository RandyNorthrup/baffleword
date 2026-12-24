// <copyright file="IHighScoreService.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Services;

using Baffleword.Core.Models;
using Baffleword.Core.Setup;

/// <summary>
/// Manages high score records, kept per high-score table (<see cref="HighScoreTable"/>: board, play style and
/// variants).
/// </summary>
public interface IHighScoreService
{
    /// <summary>
    /// Attempts to record a new high score from the completed round, in the table of the round's
    /// <see cref="GameRound.Setup"/>. Scores never compete across tables: a seeded Tournament round has the table of
    /// its board and the Seeded variant, never the plain Tournament table. Unranked rounds (Casual, Custom and Practice,
    /// <see cref="GameSetup.IsRanked"/>) never enter one, and a Daily is ranked in the Daily records instead.
    /// </summary>
    /// <param name="round">The completed game round.</param>
    /// <returns>
    /// The high score entry if it qualified, or <see langword="null"/> if it did not, the round is unranked or it is a
    /// Daily.
    /// </returns>
    Task<HighScoreEntry?> TryRecordScoreAsync(GameRound round);

    /// <summary>
    /// Gets the top scores of one high-score table.
    /// </summary>
    /// <param name="table">The table, for example <see cref="HighScoreTable.Tournament(GameMode)"/>.</param>
    /// <param name="count">The maximum number of scores to return.</param>
    /// <returns>The top scores sorted by score descending.</returns>
    Task<IReadOnlyList<HighScoreEntry>> GetTopScoresAsync(HighScoreTable table, int count = 50);
}
