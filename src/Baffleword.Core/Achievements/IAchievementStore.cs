// <copyright file="IAchievementStore.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Achievements;

using Baffleword.Core.Models;

/// <summary>
/// Persists achievement unlocks (by numeric ID, with their string key) and lifetime progress counters.
/// </summary>
/// <remarks>
/// The SQLite implementation is <c>Baffleword.Data.Repositories.AchievementStateStore</c>, over the
/// <c>Achievements</c> table (with its <c>Key</c> column) and the <c>AchievementProgress</c> table.
/// </remarks>
public interface IAchievementStore
{
    /// <summary>
    /// Gets every stored achievement row.
    /// </summary>
    /// <returns>The rows; legacy rows have a <see langword="null"/> key.</returns>
    Task<IReadOnlyList<StoredAchievement>> GetAchievementsAsync();

    /// <summary>
    /// Inserts or updates an achievement row by numeric ID, with its key.
    /// </summary>
    /// <param name="achievement">The achievement and its unlock state.</param>
    /// <param name="key">The achievement's string key.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task SaveAchievementAsync(Achievement achievement, string key);

    /// <summary>
    /// Gets every stored progress counter.
    /// </summary>
    /// <returns>The counters.</returns>
    Task<IReadOnlyList<StoredCounter>> GetCountersAsync();

    /// <summary>
    /// Sets a counter to an exact value.
    /// </summary>
    /// <param name="counterId">The counter ID.</param>
    /// <param name="value">The value; zero or more.</param>
    /// <param name="updatedAt">When the change happened (UTC).</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task SetCounterAsync(string counterId, long value, DateTime updatedAt);

    /// <summary>
    /// Adds to a counter atomically.
    /// </summary>
    /// <param name="counterId">The counter ID.</param>
    /// <param name="amount">The amount to add; zero or more.</param>
    /// <param name="updatedAt">When the change happened (UTC).</param>
    /// <returns>The stored value after the change.</returns>
    Task<long> IncrementCounterAsync(string counterId, long amount, DateTime updatedAt);
}
