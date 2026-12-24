// <copyright file="InMemoryDailyRepository.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Daily;

using Baffleword.Core.Daily;
using Baffleword.Core.Models;

/// <summary>
/// The Daily records in memory, with the SQLite repository's rules: one attempt per date and board, updates only while
/// an attempt is being played, and a completed attempt moves the streak.
/// </summary>
internal sealed class InMemoryDailyRepository : IDailyRepository
{
    private readonly Dictionary<(DateOnly Date, GameMode Board), DailyResult> _rows = [];

    public DailyStreak Streak { get; private set; }

    public IReadOnlyCollection<DailyResult> Rows => _rows.Values;

    public Task<bool> TryBeginAsync(DailyResult attempt)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        return Task.FromResult(_rows.TryAdd((attempt.Date, attempt.Board), attempt with { Outcome = DailyOutcome.Started }));
    }

    public Task<bool> SaveProgressAsync(DailyResult progress)
    {
        ArgumentNullException.ThrowIfNull(progress);
        if (!_rows.TryGetValue((progress.Date, progress.Board), out DailyResult? stored) || stored.Outcome != DailyOutcome.Started)
        {
            return Task.FromResult(false);
        }

        _rows[(progress.Date, progress.Board)] = stored with
        {
            Score = progress.Score,
            WordsFound = progress.WordsFound,
            TotalWords = progress.TotalWords,
            LongestWord = progress.LongestWord,
        };
        return Task.FromResult(true);
    }

    public Task<DailyFinish> FinishAsync(DailyResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.Outcome == DailyOutcome.Started)
        {
            throw new ArgumentException("A finished Daily is Completed or Quit.", nameof(result));
        }

        if (!_rows.TryGetValue((result.Date, result.Board), out DailyResult? stored) || stored.Outcome != DailyOutcome.Started)
        {
            return Task.FromResult(new DailyFinish(false, Streak));
        }

        _rows[(result.Date, result.Board)] = result with { StartedAtUtc = stored.StartedAtUtc, Seed = stored.Seed };
        if (result.Outcome == DailyOutcome.Completed)
        {
            Streak = Streak.Complete(result.Date);
        }

        return Task.FromResult(new DailyFinish(true, Streak));
    }

    public Task<IReadOnlyList<DailyResult>> GetDayAsync(DateOnly day) =>
        Task.FromResult<IReadOnlyList<DailyResult>>([.. _rows.Values.Where(row => row.Date == day).OrderBy(row => row.Board)]);

    public Task<IReadOnlyList<DailyResult>> GetTopAsync(GameMode board, int count) =>
        Task.FromResult<IReadOnlyList<DailyResult>>([.. _rows.Values.Where(row => row.Board == board).OrderByDescending(row => row.Score).ThenByDescending(row => row.Date).Take(count)]);

    public Task<DailyStreak> GetStreakAsync() => Task.FromResult(Streak);

    public DailyResult? Find(DateOnly date, GameMode board) => _rows.GetValueOrDefault((date, board));
}
