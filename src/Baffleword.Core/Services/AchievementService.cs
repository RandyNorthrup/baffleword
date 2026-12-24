// <copyright file="AchievementService.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Services;

using Baffleword.Core.Achievements;
using Baffleword.Core.Models;
using Microsoft.Extensions.Logging;

/// <summary>
/// Checks and unlocks achievements based on game events.
/// </summary>
/// <remarks>
/// <para>
/// Definitions come from the data-driven <see cref="AchievementCatalog"/>. A round achievement unlocks
/// when its <see cref="RoundPredicates">round predicate</see> holds for a finished round; a counter
/// achievement unlocks when its lifetime counter reaches the target. Statistic counters mirror the
/// lifetime statistics passed to <see cref="CheckAchievements"/>; running-total and best-value counters
/// are fed through <see cref="RecordEvent"/> and <see cref="RecordBest"/>. <see cref="CheckAchievements"/> also adds
/// the finished round's own events (<see cref="RoundEvents"/>: Casual, Custom and rotation) to their counters.
/// </para>
/// <para>
/// Achievements whose <see cref="AchievementDefinition.RequiredFeature"/> is not available never unlock
/// and are left out of <see cref="GetAllAchievements"/>.
/// </para>
/// <para>
/// With an <see cref="IAchievementStore"/>, unlocks (with their keys) and counter changes are written in
/// the background, in order; <see cref="FlushAsync"/> waits for them.
/// </para>
/// </remarks>
public sealed class AchievementService : IAchievementService
{
    private readonly ILogger<AchievementService> _logger;
    private readonly AchievementCatalog _catalog;
    private readonly IFeatureAvailability _features;
    private readonly IAchievementStore? _store;
    private readonly IStatisticsService? _statistics;
    private readonly TimeProvider _timeProvider;
    private readonly Lock _sync = new();
    private readonly Lock _writeSync = new();
    private readonly List<Achievement> _available;
    private readonly HashSet<string> _availableCounters;
    private readonly Dictionary<string, Achievement> _byKey;
    private readonly Dictionary<int, Achievement> _byId;
    private readonly Dictionary<string, long> _counters = new(StringComparer.Ordinal);
    private Task _pendingWrites = Task.CompletedTask;

    /// <summary>
    /// Initializes a new instance of the <see cref="AchievementService"/> class.
    /// </summary>
    /// <param name="logger">The logger instance.</param>
    /// <param name="store">Where unlocks and counters are saved; nothing is saved without one.</param>
    /// <param name="features">Which features have shipped; defaults to <see cref="FeatureAvailability.Shipped"/>.</param>
    /// <param name="statistics">The lifetime statistics that seed the statistic counters on <see cref="LoadAsync"/>.</param>
    /// <param name="catalog">The achievement catalog; defaults to <see cref="AchievementCatalog.Default"/>.</param>
    /// <param name="timeProvider">The clock for unlock and counter times; defaults to <see cref="TimeProvider.System"/>.</param>
    public AchievementService(
        ILogger<AchievementService> logger,
        IAchievementStore? store = null,
        IFeatureAvailability? features = null,
        IStatisticsService? statistics = null,
        AchievementCatalog? catalog = null,
        TimeProvider? timeProvider = null)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _store = store;
        _features = features ?? FeatureAvailability.Shipped;
        _statistics = statistics;
        _catalog = catalog ?? AchievementCatalog.Default;
        _timeProvider = timeProvider ?? TimeProvider.System;

        List<Achievement> achievements = [
            .. _catalog.Achievements.Select(definition => new Achievement
            {
                Id = definition.Id,
                Name = definition.Name,
                Description = definition.Description,
                Definition = definition,
            })
        ];
        _available = [.. achievements.Where(a => a.Definition!.IsAvailable(_features))];
        _availableCounters = _available.Select(a => a.Definition!.Counter).OfType<string>().ToHashSet(StringComparer.Ordinal);
        _byKey = achievements.ToDictionary(a => a.Key, StringComparer.Ordinal);
        _byId = achievements.ToDictionary(a => a.Id);
    }

    /// <summary>
    /// Gets the catalog the service evaluates.
    /// </summary>
    public AchievementCatalog Catalog => _catalog;

    /// <inheritdoc/>
    public IReadOnlyList<Achievement> GetAllAchievements() => _available;

    /// <inheritdoc/>
    public IReadOnlyList<Achievement> CheckAchievements(GameRound round, GameStatistics statistics)
    {
        ArgumentNullException.ThrowIfNull(round);
        ArgumentNullException.ThrowIfNull(statistics);

        DateTime now = UtcNow();
        List<Achievement> newlyUnlocked = [];
        lock (_sync)
        {
            MirrorStatistics(statistics, now);
            CountRoundEvents(round, now);
            foreach (Achievement achievement in _available)
            {
                if (!achievement.IsUnlocked && IsConditionMet(achievement.Definition!, round, statistics))
                {
                    Unlock(achievement, now, newlyUnlocked);
                }
            }
        }

        LogUnlocks(newlyUnlocked);
        return newlyUnlocked;
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentException"><paramref name="counterId"/> is not a running-total counter in the catalog.</exception>
    public IReadOnlyList<Achievement> RecordEvent(string counterId, long amount = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        AchievementCounterDefinition counter = RequireCounter(counterId, CounterKind.Total);
        if (!_availableCounters.Contains(counter.Id))
        {
            return [];
        }

        DateTime now = UtcNow();
        List<Achievement> newlyUnlocked = [];
        lock (_sync)
        {
            _counters[counter.Id] = checked(_counters.GetValueOrDefault(counter.Id) + amount);
            QueueWrite(store => store.IncrementCounterAsync(counter.Id, amount, now), counter.Id);
            UnlockReached(counter.Id, now, newlyUnlocked);
        }

        LogUnlocks(newlyUnlocked);
        return newlyUnlocked;
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentException"><paramref name="counterId"/> is not a best-value counter in the catalog.</exception>
    public IReadOnlyList<Achievement> RecordBest(string counterId, long value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        AchievementCounterDefinition counter = RequireCounter(counterId, CounterKind.Best);
        if (!_availableCounters.Contains(counter.Id))
        {
            return [];
        }

        DateTime now = UtcNow();
        List<Achievement> newlyUnlocked = [];
        lock (_sync)
        {
            if (value > _counters.GetValueOrDefault(counter.Id))
            {
                _counters[counter.Id] = value;
                QueueWrite(store => store.SetCounterAsync(counter.Id, value, now), counter.Id);
                UnlockReached(counter.Id, now, newlyUnlocked);
            }
        }

        LogUnlocks(newlyUnlocked);
        return newlyUnlocked;
    }

    /// <inheritdoc/>
    public AchievementProgress GetProgress(Achievement achievement)
    {
        ArgumentNullException.ThrowIfNull(achievement);
        AchievementDefinition? definition = achievement.Definition ?? Resolve(achievement.Key, achievement.Id)?.Definition;
        if (definition is not { ShowsProgress: true, Counter: { } counterId })
        {
            return AchievementProgress.None;
        }

        lock (_sync)
        {
            return new AchievementProgress(_counters.GetValueOrDefault(counterId), definition.Target);
        }
    }

    /// <summary>
    /// Gets a counter's current value.
    /// </summary>
    /// <param name="counterId">The counter ID.</param>
    /// <returns>The value; zero for a counter that has never changed.</returns>
    public long GetCounterValue(string counterId)
    {
        ArgumentNullException.ThrowIfNull(counterId);
        lock (_sync)
        {
            return _counters.GetValueOrDefault(counterId);
        }
    }

    /// <summary>
    /// Loads previously unlocked achievement states from persistence.
    /// </summary>
    /// <param name="savedAchievements">The saved achievement states.</param>
    /// <remarks>
    /// Each saved row is matched by its key, or by its numeric ID when it has none (rows written before
    /// keys existed). Unlocks only ever add: loading the same rows again changes nothing, and an earlier
    /// unlock date wins.
    /// </remarks>
    public void LoadState(IReadOnlyList<Achievement> savedAchievements)
    {
        ArgumentNullException.ThrowIfNull(savedAchievements);

        lock (_sync)
        {
            foreach (Achievement saved in savedAchievements)
            {
                if (Resolve(string.IsNullOrEmpty(saved.Key) ? null : saved.Key, saved.Id) is { } achievement)
                {
                    Merge(achievement, saved.IsUnlocked, saved.UnlockedAt);
                }
            }
        }
    }

    /// <inheritdoc/>
    public async Task LoadAsync()
    {
        IReadOnlyList<StoredAchievement> rows = _store is null ? [] : await _store.GetAchievementsAsync().ConfigureAwait(false);
        IReadOnlyList<StoredCounter> storedCounters = _store is null ? [] : await _store.GetCountersAsync().ConfigureAwait(false);
        GameStatistics? statistics = _statistics is null ? null : await _statistics.GetStatisticsAsync().ConfigureAwait(false);

        DateTime now = UtcNow();
        lock (_sync)
        {
            foreach (StoredAchievement row in rows)
            {
                LoadRow(row);
            }

            foreach (StoredCounter stored in storedCounters)
            {
                LoadCounter(stored);
            }

            if (statistics is not null)
            {
                MirrorStatistics(statistics, now);
            }

            foreach (Achievement achievement in _available)
            {
                if (!achievement.IsUnlocked && achievement.Definition is { RequiredFeature: AchievementFeature.Arcade or AchievementFeature.Endless, Counter: { } id } definition
                    && _counters.GetValueOrDefault(id) >= definition.Target)
                {
                    Unlock(achievement, now, null);
                }
            }
        }

        await FlushAsync().ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task FlushAsync()
    {
        lock (_writeSync)
        {
            return _pendingWrites;
        }
    }

    private static void Merge(Achievement achievement, bool isUnlocked, DateTime? unlockedAt)
    {
        if (!isUnlocked)
        {
            return;
        }

        if (!achievement.IsUnlocked)
        {
            achievement.IsUnlocked = true;
            achievement.UnlockedAt = unlockedAt;
        }
        else if (unlockedAt is { } stored && (achievement.UnlockedAt is null || stored < achievement.UnlockedAt))
        {
            achievement.UnlockedAt = stored;
        }
    }

    private static Achievement Snapshot(Achievement achievement) => new()
    {
        Id = achievement.Id,
        Name = achievement.Name,
        Description = achievement.Description,
        IsUnlocked = achievement.IsUnlocked,
        UnlockedAt = achievement.UnlockedAt,
    };

    private void LoadRow(StoredAchievement row)
    {
        Achievement? achievement = Resolve(row.Key, row.Id);
        if (achievement is null)
        {
            if (_logger.IsEnabled(LogLevel.Warning))
            {
                _logger.LogWarning("Ignoring stored achievement {Id} with unknown key {Key}", row.Id, row.Key);
            }

            return;
        }

        Merge(achievement, row.IsUnlocked, row.UnlockedAt);

        // Rows saved before keys existed (the original 26) or under another ID are rewritten with the key.
        if (row.Id != achievement.Id || !string.Equals(row.Key, achievement.Key, StringComparison.Ordinal))
        {
            QueueSave(achievement);
        }
    }

    private void LoadCounter(StoredCounter stored)
    {
        if (_catalog.FindCounter(stored.Id) is not { } counter)
        {
            if (_logger.IsEnabled(LogLevel.Warning))
            {
                _logger.LogWarning("Ignoring stored progress counter with unknown ID {Id}", stored.Id);
            }

            return;
        }

        if (!_availableCounters.Contains(stored.Id))
        {
            return;
        }

        // A statistic counter is a mirror of its statistic; the others only ever grow, so the larger value wins.
        _counters[counter.Id] = counter.Kind == CounterKind.Statistic
            ? stored.Value
            : Math.Max(stored.Value, _counters.GetValueOrDefault(counter.Id));
    }

    private Achievement? Resolve(string? key, int id)
    {
        if (!string.IsNullOrEmpty(key))
        {
            return _byKey.GetValueOrDefault(key);
        }

        return _byId.GetValueOrDefault(id);
    }

    private void MirrorStatistics(GameStatistics statistics, DateTime now)
    {
        foreach (AchievementCounterDefinition counter in _catalog.Counters)
        {
            if (counter.Kind != CounterKind.Statistic || !_features.IsAvailable(counter.Feature))
            {
                continue;
            }

            long value = Math.Max(0, counter.ReadStatistic(statistics) ?? 0);
            if (!_counters.TryGetValue(counter.Id, out long current) || current != value)
            {
                _counters[counter.Id] = value;
                QueueWrite(store => store.SetCounterAsync(counter.Id, value, now), counter.Id);
            }
        }
    }

    private void CountRoundEvents(GameRound round, DateTime now)
    {
        foreach (string counterId in RoundEvents.For(round))
        {
            if (_catalog.FindCounter(counterId) is not { Kind: CounterKind.Total } counter || !_features.IsAvailable(counter.Feature))
            {
                continue;
            }

            _counters[counter.Id] = checked(_counters.GetValueOrDefault(counter.Id) + 1);
            QueueWrite(store => store.IncrementCounterAsync(counter.Id, 1, now), counter.Id);
        }
    }

    private bool IsConditionMet(AchievementDefinition definition, GameRound round, GameStatistics statistics)
    {
        return definition.Round is { } condition
            ? RoundPredicates.IsMet(condition, round, statistics)
            : _counters.GetValueOrDefault(definition.Counter!) >= definition.Target;
    }

    private void UnlockReached(string counterId, DateTime now, List<Achievement> newlyUnlocked)
    {
        long value = _counters.GetValueOrDefault(counterId);
        foreach (Achievement achievement in _available)
        {
            AchievementDefinition definition = achievement.Definition!;
            if (!achievement.IsUnlocked && definition.Counter == counterId && value >= definition.Target)
            {
                Unlock(achievement, now, newlyUnlocked);
            }
        }
    }

    private void Unlock(Achievement achievement, DateTime now, List<Achievement>? newlyUnlocked)
    {
        achievement.IsUnlocked = true;
        achievement.UnlockedAt = now;
        newlyUnlocked?.Add(achievement);
        QueueSave(achievement);
    }

    private void QueueSave(Achievement achievement)
    {
        Achievement snapshot = Snapshot(achievement);
        string key = achievement.Key;
        QueueWrite(store => store.SaveAchievementAsync(snapshot, key), key);
    }

    private void QueueWrite(Func<IAchievementStore, Task> write, string what)
    {
        if (_store is not { } store)
        {
            return;
        }

        lock (_writeSync)
        {
            _pendingWrites = WriteAfterAsync(_pendingWrites, store, write, what);
        }
    }

    private async Task WriteAfterAsync(Task previous, IAchievementStore store, Func<IAchievementStore, Task> write, string what)
    {
        // Writes run one after another, off the caller's thread, so a round end never waits on the disk.
        await previous.ConfigureAwait(false);
        try
        {
            await Task.Run(() => write(store)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Could not save achievement state for {What}", what);
        }
    }

    private AchievementCounterDefinition RequireCounter(string counterId, CounterKind kind)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(counterId);
        AchievementCounterDefinition counter = _catalog.FindCounter(counterId)
            ?? throw new ArgumentException($"Unknown achievement counter '{counterId}'.", nameof(counterId));
        if (counter.Kind != kind)
        {
            throw new ArgumentException($"Counter '{counterId}' is a {counter.Kind} counter, not a {kind} counter.", nameof(counterId));
        }

        return counter;
    }

    private void LogUnlocks(List<Achievement> newlyUnlocked)
    {
        if (newlyUnlocked.Count == 0 || !_logger.IsEnabled(LogLevel.Information))
        {
            return;
        }

        foreach (Achievement achievement in newlyUnlocked)
        {
            _logger.LogInformation("Achievement unlocked: {Name}", achievement.Name);
        }
    }

    private DateTime UtcNow() => _timeProvider.GetUtcNow().UtcDateTime;
}
