// <copyright file="IArcadeProgressRepository.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// Where arcade progress is saved: each Level Run level's best result, and every finished run.
/// </summary>
public interface IArcadeProgressRepository
{
    /// <summary>
    /// Reads every saved level's progress.
    /// </summary>
    /// <returns>One record per level played; levels never played have none.</returns>
    Task<IReadOnlyList<ArcadeLevelRecord>> GetLevelsAsync();

    /// <summary>
    /// Saves a played level: one more play (and clear), its stars and score kept when they beat the best, and the first
    /// clear's time kept.
    /// </summary>
    /// <param name="result">The level's result.</param>
    /// <param name="finishedAtUtc">When the level ended, in UTC.</param>
    /// <returns>The level's progress after the save.</returns>
    Task<ArcadeLevelRecord> RecordLevelAsync(ArcadeLevelResult result, DateTime finishedAtUtc);

    /// <summary>
    /// Saves a finished run.
    /// </summary>
    /// <param name="run">The run.</param>
    /// <returns>A task that completes when the run is saved.</returns>
    Task RecordRunAsync(ArcadeRunRecord run);

    /// <summary>
    /// Reads the bests over every saved run.
    /// </summary>
    /// <returns>The bests; <see cref="ArcadeBests.None"/> before the first run.</returns>
    Task<ArcadeBests> GetBestsAsync();

    /// <summary>
    /// Reads a mode's best runs.
    /// </summary>
    /// <param name="mode">The mode.</param>
    /// <param name="count">How many, at most.</param>
    /// <returns>The runs, best score first (the earlier first on a tie).</returns>
    Task<IReadOnlyList<ArcadeRunRecord>> GetTopRunsAsync(ArcadeMode mode, int count);

    /// <summary>Gets this week's local ranked scores, best first.</summary>
    /// <param name="weekId">The weekly course identifier.</param>
    /// <returns>Up to ten completed or failed attempts.</returns>
    Task<IReadOnlyList<ArcadeRunRecord>> GetWeeklyScoresAsync(string weekId);
}
