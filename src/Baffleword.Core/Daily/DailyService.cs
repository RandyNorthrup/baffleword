// <copyright file="DailyService.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Daily;

using Baffleword.Core.Models;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging;

/// <summary>
/// The Daily on the player's local clock (<see cref="TimeProvider.LocalTimeZone"/>), over the Daily records in an
/// <see cref="IDailyRepository"/>.
/// </summary>
/// <remarks>
/// Every write goes through one queue, in order, so the score saved while a round is played can never land after (and
/// undo) its final result, and a read waits for the writes before it. Saving progress never throws: a failure is logged
/// and the next save or the final result carries the score.
/// </remarks>
public sealed class DailyService : IDailyService
{
    private static readonly GameMode[] _boards = [GameMode.Standard, GameMode.BigBoard, GameMode.SuperBoard];

    // Clock changes move local time in steps of at least a quarter hour.
    private static readonly TimeSpan _clockChangeStep = TimeSpan.FromMinutes(15);

    private readonly IDailyRepository _repository;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<DailyService> _logger;
    private readonly Lock _sync = new();
    private Task _pending = Task.CompletedTask;

    /// <summary>
    /// Initializes a new instance of the <see cref="DailyService"/> class.
    /// </summary>
    /// <param name="repository">The Daily records.</param>
    /// <param name="timeProvider">The clock: its local time zone decides the date of the Dailies.</param>
    /// <param name="logger">The logger instance.</param>
    public DailyService(IDailyRepository repository, TimeProvider timeProvider, ILogger<DailyService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc/>
    public IReadOnlyList<GameMode> Boards => _boards;

    /// <inheritdoc/>
    public DateOnly Today => DateOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime);

    /// <inheritdoc/>
    public TimeSpan TimeUntilNextDaily
    {
        get
        {
            DateTimeOffset now = _timeProvider.GetUtcNow();
            TimeSpan left = NextMidnight(now, _timeProvider.LocalTimeZone) - now;
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }
    }

    /// <summary>
    /// Gets the instant the next local day begins after <paramref name="now"/>: the next midnight on the local clock,
    /// or the first moment after it when a clock change skips midnight, and the earlier of two midnights when a clock
    /// change repeats it.
    /// </summary>
    /// <param name="now">The current instant.</param>
    /// <param name="zone">The player's time zone.</param>
    /// <returns>The instant the next Dailies start.</returns>
    public static DateTimeOffset NextMidnight(DateTimeOffset now, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(zone);
        DateTime midnight = TimeZoneInfo.ConvertTime(now, zone).Date.AddDays(1);
        while (zone.IsInvalidTime(midnight))
        {
            // Midnight was skipped: the day starts at the first local time that exists.
            midnight += _clockChangeStep;
        }

        TimeSpan offset = zone.IsAmbiguousTime(midnight)
            ? zone.GetAmbiguousTimeOffsets(midnight).Max()
            : zone.GetUtcOffset(midnight);
        return new DateTimeOffset(midnight, offset);
    }

    /// <inheritdoc/>
    public async Task<DailyDay> GetDayAsync(DateOnly day)
    {
        await FlushAsync().ConfigureAwait(false);
        IReadOnlyList<DailyResult> results = await _repository.GetDayAsync(day).ConfigureAwait(false);
        DailyStreak streak = await _repository.GetStreakAsync().ConfigureAwait(false);
        return new DailyDay(day, results, streak);
    }

    /// <inheritdoc/>
    public Task<bool> TryBeginAsync(GameSetup setup)
    {
        DailyResult attempt = DailyResult.Started(setup, _timeProvider.GetUtcNow().UtcDateTime);
        return Enqueue(async () =>
        {
            bool spent = await _repository.TryBeginAsync(attempt).ConfigureAwait(false);
            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation(
                    "Daily {Date} {Board}: attempt spent now {Spent} (false means it was already played)",
                    DailySeed.FormatDate(attempt.Date),
                    attempt.Board,
                    spent);
            }

            return spent;
        });
    }

    /// <inheritdoc/>
    public void SaveProgress(GameRound round)
    {
        DailyResult progress = DailyResult.From(round, DailyOutcome.Started, finishedAtUtc: null);
        _ = Enqueue(async () =>
        {
            try
            {
                return await _repository.SaveProgressAsync(progress).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _logger.LogWarning(ex, "Could not save the Daily score so far; the next save carries it");
                return false;
            }
        });
    }

    /// <inheritdoc/>
    public Task<DailyCompletion> CompleteAsync(GameRound round)
    {
        DailyResult result = DailyResult.From(round, DailyOutcome.Completed, _timeProvider.GetUtcNow().UtcDateTime);
        return Enqueue(async () =>
        {
            DailyStreak before = await _repository.GetStreakAsync().ConfigureAwait(false);
            DailyFinish finish = await _repository.FinishAsync(result).ConfigureAwait(false);
            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation(
                    "Daily {Date} {Board} completed with {Score} points (recorded: {Recorded}); streak {Current}, best {Best}",
                    DailySeed.FormatDate(result.Date),
                    result.Board,
                    result.Score,
                    finish.Recorded,
                    finish.Streak.Current,
                    finish.Streak.Best);
            }

            return new DailyCompletion(result, finish.Streak, finish.Recorded)
            {
                StreakGrew = finish.Recorded && finish.Streak.CurrentOn(result.Date) > before.CurrentOn(result.Date),
            };
        });
    }

    /// <inheritdoc/>
    public Task QuitAsync(GameRound round)
    {
        DailyResult result = DailyResult.From(round, DailyOutcome.Quit, _timeProvider.GetUtcNow().UtcDateTime);
        return Enqueue(async () =>
        {
            DailyFinish finish = await _repository.FinishAsync(result).ConfigureAwait(false);
            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation(
                    "Daily {Date} {Board} quit with {Score} points (recorded: {Recorded})",
                    DailySeed.FormatDate(result.Date),
                    result.Board,
                    result.Score,
                    finish.Recorded);
            }

            return finish.Recorded;
        });
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<DailyResult>> GetTopAsync(GameMode board, int count)
    {
        await FlushAsync().ConfigureAwait(false);
        return await _repository.GetTopAsync(board, count).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task FlushAsync()
    {
        lock (_sync)
        {
            return _pending;
        }
    }

    private static async Task<T> RunAfterAsync<T>(Task previous, Func<Task<T>> work)
    {
        await previous.ConfigureAwait(false);
        return await work().ConfigureAwait(false);
    }

    private Task<T> Enqueue<T>(Func<Task<T>> work)
    {
        lock (_sync)
        {
            Task<T> next = RunAfterAsync(_pending, work);
            _pending = SettleAsync(next);
            return next;
        }
    }

    // The queue moves on whatever happens to one write; the caller of that write sees its failure.
    private async Task SettleAsync(Task write)
    {
        try
        {
            await write.ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "A Daily record write failed");
        }
    }
}
