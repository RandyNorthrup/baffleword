// <copyright file="InMemoryArcadeProgressRepository.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using Baffleword.Core.Arcade;

/// <summary>
/// The Arcade's progress in memory: each level's best, and every run.
/// </summary>
internal sealed class InMemoryArcadeProgressRepository : IArcadeProgressRepository
{
    private readonly Dictionary<(string World, int Level), ArcadeLevelRecord> _levels = [];

    public List<ArcadeRunRecord> Runs { get; } = [];

    /// <summary>Gets or sets a task each level result waits for before it is recorded, to hold a finish open.</summary>
    public Task? LevelGate { get; set; }

    public List<ArcadeLevelResult> LevelResults { get; } = [];

    public Task<IReadOnlyList<ArcadeLevelRecord>> GetLevelsAsync() =>
        Task.FromResult<IReadOnlyList<ArcadeLevelRecord>>([.. _levels.Values.OrderBy(level => level.WorldId, StringComparer.Ordinal).ThenBy(level => level.Level)]);

    public async Task<ArcadeLevelRecord> RecordLevelAsync(ArcadeLevelResult result, DateTime finishedAtUtc)
    {
        if (LevelGate is { } gate)
        {
            await gate;
        }

        LevelResults.Add(result);
        int clears = result.Cleared ? 1 : 0;
        DateTime? clearedAt = result.Cleared ? finishedAtUtc : null;
        ArcadeLevelRecord record = new(result.WorldId, result.Level, result.Stars, result.Score, 1, clears, clearedAt);
        if (_levels.TryGetValue((result.WorldId, result.Level), out ArcadeLevelRecord? before))
        {
            record = before with
            {
                BestStars = Math.Max(before.BestStars, result.Stars),
                BestScore = Math.Max(before.BestScore, result.Score),
                Plays = before.Plays + 1,
                Clears = before.Clears + clears,
                FirstClearedAtUtc = before.FirstClearedAtUtc ?? clearedAt,
            };
        }

        _levels[(result.WorldId, result.Level)] = record;
        return record;
    }

    public Task RecordRunAsync(ArcadeRunRecord run)
    {
        Runs.Add(run);
        return Task.CompletedTask;
    }

    public Task<ArcadeBests> GetBestsAsync()
    {
        ArcadeRunRecord[] endless = [.. Runs.Where(run => run.Mode == ArcadeMode.Endless)];
        ArcadeRunRecord[] levelRuns = [.. Runs.Where(run => run.Mode == ArcadeMode.LevelRun)];
        return Task.FromResult(new ArcadeBests(
            endless.Length,
            endless.Select(run => run.Score).DefaultIfEmpty(0).Max(),
            endless.Select(run => run.PlayTime).DefaultIfEmpty(TimeSpan.Zero).Max(),
            levelRuns.Length,
            levelRuns.Select(run => run.Score).DefaultIfEmpty(0).Max()));
    }

    public async Task<IReadOnlyList<ArcadeRunRecord>> GetWeeklyScoresAsync(string weekId)
    {
        var runs = await GetTopRunsAsync(ArcadeMode.WeeklyGauntlet, int.MaxValue);
        return [.. runs.Where(run => run.WorldId == weekId && run.Outcome != ArcadeRunOutcome.Quit).Take(10)];
    }

    public Task<IReadOnlyList<ArcadeRunRecord>> GetTopRunsAsync(ArcadeMode mode, int count) =>
        Task.FromResult<IReadOnlyList<ArcadeRunRecord>>([.. Runs.Where(run => run.Mode == mode).OrderByDescending(run => run.Score).Take(count)]);

    public void Seed(ArcadeLevelRecord record) => _levels[(record.WorldId, record.Level)] = record;
}
