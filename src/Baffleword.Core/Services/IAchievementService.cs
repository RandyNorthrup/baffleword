// <copyright file="IAchievementService.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Services;

using Baffleword.Core.Achievements;
using Baffleword.Core.Models;

/// <summary>
/// Checks and unlocks achievements based on game events.
/// </summary>
public interface IAchievementService
{
    /// <summary>
    /// Checks all achievement conditions against the completed round and statistics, after adding the round's own
    /// events (<see cref="RoundEvents"/>: Casual, Custom and rotation) to their counters. Call it once per completed
    /// round.
    /// </summary>
    /// <param name="round">The completed game round.</param>
    /// <param name="statistics">The player's lifetime statistics.</param>
    /// <returns>A list of newly unlocked achievements.</returns>
    IReadOnlyList<Achievement> CheckAchievements(GameRound round, GameStatistics statistics);

    /// <summary>
    /// Gets all achievement definitions.
    /// </summary>
    /// <returns>All achievements with their current unlock state.</returns>
    /// <remarks>Only achievements whose feature is available are listed.</remarks>
    IReadOnlyList<Achievement> GetAllAchievements();

    /// <summary>
    /// Gets how far an achievement is towards its target.
    /// </summary>
    /// <param name="achievement">The achievement.</param>
    /// <returns>The progress, or <see cref="AchievementProgress.None"/> for an achievement without a progress bar.</returns>
    AchievementProgress GetProgress(Achievement achievement);

    /// <summary>
    /// Adds to a running-total counter (for example ice layers thawed) and unlocks any achievement it now reaches.
    /// </summary>
    /// <param name="counterId">The counter ID from the catalog.</param>
    /// <param name="amount">The amount to add; zero or more.</param>
    /// <returns>The newly unlocked achievements.</returns>
    IReadOnlyList<Achievement> RecordEvent(string counterId, long amount = 1);

    /// <summary>
    /// Reports a value for a best-value counter (for example a Daily streak) and unlocks any achievement it now reaches.
    /// </summary>
    /// <param name="counterId">The counter ID from the catalog.</param>
    /// <param name="value">The value reached; the counter keeps the highest value ever reported.</param>
    /// <returns>The newly unlocked achievements.</returns>
    IReadOnlyList<Achievement> RecordBest(string counterId, long value);

    /// <summary>
    /// Loads unlocks and progress counters from storage, gives legacy rows their keys, and waits for
    /// those writes. Safe to call more than once.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task LoadAsync();

    /// <summary>
    /// Waits until every queued unlock and counter write has reached storage.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task FlushAsync();
}
