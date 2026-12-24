// <copyright file="FakeAchievementStore.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Achievements;

using Baffleword.Core.Achievements;
using Baffleword.Core.Models;

/// <summary>
/// An in-memory <see cref="IAchievementStore"/> that behaves like the SQLite tables: rows upsert by
/// numeric ID, counters are set or atomically incremented. Every write is logged in order.
/// </summary>
internal sealed class FakeAchievementStore : IAchievementStore
{
    private readonly Lock _sync = new();
    private readonly SortedDictionary<int, StoredAchievement> _rows = [];
    private readonly SortedDictionary<string, long> _counters = new(StringComparer.Ordinal);
    private readonly List<string> _writes = [];

    /// <summary>Gets or sets a value indicating whether every write throws, to simulate a broken disk.</summary>
    public bool FailWrites { get; set; }

    public IReadOnlyList<string> Writes
    {
        get
        {
            lock (_sync)
            {
                return [.. _writes];
            }
        }
    }

    public StoredAchievement? Row(int id)
    {
        lock (_sync)
        {
            return _rows.GetValueOrDefault(id);
        }
    }

    public IReadOnlyList<StoredAchievement> Rows()
    {
        lock (_sync)
        {
            return [.. _rows.Values];
        }
    }

    public long? Counter(string id)
    {
        lock (_sync)
        {
            return _counters.TryGetValue(id, out long value) ? value : null;
        }
    }

    /// <summary>Seeds a row as an older build would have written it.</summary>
    /// <param name="row">The row.</param>
    public void Seed(StoredAchievement row)
    {
        lock (_sync)
        {
            _rows[row.Id] = row;
        }
    }

    /// <summary>Seeds a counter.</summary>
    /// <param name="id">The counter ID.</param>
    /// <param name="value">The stored value.</param>
    public void SeedCounter(string id, long value)
    {
        lock (_sync)
        {
            _counters[id] = value;
        }
    }

    public Task<IReadOnlyList<StoredAchievement>> GetAchievementsAsync() =>
        Task.FromResult(Rows());

    public Task SaveAchievementAsync(Achievement achievement, string key)
    {
        lock (_sync)
        {
            ThrowIfFailing();
            _rows[achievement.Id] = new StoredAchievement(achievement.Id, key, achievement.IsUnlocked, achievement.UnlockedAt);
            _writes.Add($"save {key}");
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<StoredCounter>> GetCountersAsync()
    {
        lock (_sync)
        {
            return Task.FromResult<IReadOnlyList<StoredCounter>>([.. _counters.Select(c => new StoredCounter(c.Key, c.Value))]);
        }
    }

    public Task SetCounterAsync(string counterId, long value, DateTime updatedAt)
    {
        lock (_sync)
        {
            ThrowIfFailing();
            _counters[counterId] = value;
            _writes.Add($"set {counterId}={value}");
        }

        return Task.CompletedTask;
    }

    public Task<long> IncrementCounterAsync(string counterId, long amount, DateTime updatedAt)
    {
        lock (_sync)
        {
            ThrowIfFailing();
            long value = _counters.GetValueOrDefault(counterId) + amount;
            _counters[counterId] = value;
            _writes.Add($"add {counterId}+{amount}");
            return Task.FromResult(value);
        }
    }

    private void ThrowIfFailing()
    {
        if (FailWrites)
        {
            throw new IOException("disk is gone");
        }
    }
}
