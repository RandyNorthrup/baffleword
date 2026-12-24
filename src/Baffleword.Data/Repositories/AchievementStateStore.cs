// <copyright file="AchievementStateStore.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Repositories;

using Baffleword.Core.Achievements;
using Baffleword.Core.Models;
using Baffleword.Data.Models;

/// <summary>
/// The SQLite <see cref="IAchievementStore"/>: achievement unlocks with their keys and the lifetime
/// progress counters, through <see cref="AchievementRepository"/>'s key and progress API.
/// </summary>
public sealed class AchievementStateStore : IAchievementStore
{
    private readonly AchievementRepository _repository;

    /// <summary>
    /// Initializes a new instance of the <see cref="AchievementStateStore"/> class.
    /// </summary>
    /// <param name="database">The database instance.</param>
    public AchievementStateStore(BafflewordDatabase database)
    {
        _repository = new AchievementRepository(database ?? throw new ArgumentNullException(nameof(database)));
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<StoredAchievement>> GetAchievementsAsync()
    {
        IReadOnlyList<AchievementRecord> records = await _repository.GetAllWithKeysAsync().ConfigureAwait(false);
        return [
            .. records.Select(record => new StoredAchievement(
                record.Achievement.Id,
                record.Key,
                record.Achievement.IsUnlocked,
                record.Achievement.UnlockedAt))
        ];
    }

    /// <inheritdoc/>
    public Task SaveAchievementAsync(Achievement achievement, string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return _repository.SaveAsync(achievement, key);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<StoredCounter>> GetCountersAsync()
    {
        IReadOnlyList<AchievementProgressRecord> records = await _repository.GetAllProgressAsync().ConfigureAwait(false);
        return [.. records.Select(record => new StoredCounter(record.Id, record.Counter))];
    }

    /// <inheritdoc/>
    public Task SetCounterAsync(string counterId, long value, DateTime updatedAt) =>
        _repository.SetProgressAsync(counterId, value, updatedAt);

    /// <inheritdoc/>
    public Task<long> IncrementCounterAsync(string counterId, long amount, DateTime updatedAt) =>
        _repository.IncrementProgressAsync(counterId, amount, updatedAt);
}
