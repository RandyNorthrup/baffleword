// <copyright file="IDailyRepository.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Daily;

using Baffleword.Core.Models;

/// <summary>
/// Stores the Daily records (one attempt per date and board) and the streak.
/// </summary>
/// <remarks>
/// The attempt is the guard against replaying a Daily: <see cref="TryBeginAsync"/> stores it once and refuses a second
/// one for the same date and board, and a finished attempt is never changed again. Finishing a completed attempt and
/// moving the streak happen together, so the streak can never count an attempt the records do not show.
/// </remarks>
public interface IDailyRepository
{
    /// <summary>
    /// Spends the attempt of a date and board by storing it, unless one is already stored.
    /// </summary>
    /// <param name="attempt">The attempt, as <see cref="DailyResult.Started"/> describes it.</param>
    /// <returns><see langword="true"/> if the attempt was stored; <see langword="false"/> if that Daily was already played.</returns>
    Task<bool> TryBeginAsync(DailyResult attempt);

    /// <summary>
    /// Saves the score so far of an attempt that is still being played, so a round cut off by a crash keeps it.
    /// </summary>
    /// <param name="progress">The attempt as it stands.</param>
    /// <returns><see langword="true"/> if a started attempt was updated; <see langword="false"/> if it had finished or does not exist.</returns>
    Task<bool> SaveProgressAsync(DailyResult progress);

    /// <summary>
    /// Finishes an attempt that is still being played with its final result. A <see cref="DailyOutcome.Completed"/>
    /// result also moves the streak (<see cref="DailyStreak.Complete"/>), in the same transaction.
    /// </summary>
    /// <param name="result">The final result: <see cref="DailyOutcome.Completed"/> or <see cref="DailyOutcome.Quit"/>.</param>
    /// <returns>Whether the attempt was finished, and the streak after it.</returns>
    /// <exception cref="ArgumentException"><paramref name="result"/> is still <see cref="DailyOutcome.Started"/>.</exception>
    Task<DailyFinish> FinishAsync(DailyResult result);

    /// <summary>
    /// Gets the attempts of one date, one per board played.
    /// </summary>
    /// <param name="day">The Daily's date.</param>
    /// <returns>The attempts, in board order.</returns>
    Task<IReadOnlyList<DailyResult>> GetDayAsync(DateOnly day);

    /// <summary>
    /// Gets a board's best Daily attempts, highest score first (the newest first among equal scores).
    /// </summary>
    /// <param name="board">The board.</param>
    /// <param name="count">The maximum number of attempts.</param>
    /// <returns>The best attempts.</returns>
    Task<IReadOnlyList<DailyResult>> GetTopAsync(GameMode board, int count);

    /// <summary>
    /// Gets the streak.
    /// </summary>
    /// <returns>The stored streak; <see cref="DailyStreak.None"/> before the first completed Daily.</returns>
    Task<DailyStreak> GetStreakAsync();
}
