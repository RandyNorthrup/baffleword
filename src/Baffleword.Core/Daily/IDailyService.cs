// <copyright file="IDailyService.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Daily;

using Baffleword.Core.Models;
using Baffleword.Core.Setup;

/// <summary>
/// The Daily: three boards a day (4x4, 5x5 and 6x6) on the player's local date, one ranked attempt each, and the
/// streak.
/// </summary>
/// <remarks>
/// An attempt is spent when its round starts (<see cref="TryBeginAsync"/>) and can't be taken again, so quitting and
/// restarting never rerolls or retries a Daily: quitting keeps the score so far, and the score is saved as the round is
/// played. Only a Daily played to the end of its timer counts toward the streak.
/// </remarks>
public interface IDailyService
{
    /// <summary>
    /// Gets the boards that have a Daily, in display order: Standard, Big Board and Super Board.
    /// </summary>
    IReadOnlyList<GameMode> Boards { get; }

    /// <summary>
    /// Gets today's date on the player's local clock: the date of today's Dailies.
    /// </summary>
    DateOnly Today { get; }

    /// <summary>
    /// Gets the time left until the next Dailies: the next local midnight, allowing for clock changes.
    /// </summary>
    TimeSpan TimeUntilNextDaily { get; }

    /// <summary>
    /// Gets one day's Dailies as the player stands: the attempts already spent and the streak. Writes still queued are
    /// stored first.
    /// </summary>
    /// <param name="day">The date of the Dailies.</param>
    /// <returns>That date's attempts and the streak.</returns>
    Task<DailyDay> GetDayAsync(DateOnly day);

    /// <summary>
    /// Spends the attempt of a Daily setup as its round starts.
    /// </summary>
    /// <param name="setup">The Daily setup (<see cref="GameSetup.Daily"/>).</param>
    /// <returns><see langword="true"/> if the attempt was spent now; <see langword="false"/> if that Daily was already played.</returns>
    /// <exception cref="ArgumentException"><paramref name="setup"/> is not a Daily.</exception>
    Task<bool> TryBeginAsync(GameSetup setup);

    /// <summary>
    /// Saves the score so far of a Daily round being played, in the background and in order.
    /// </summary>
    /// <param name="round">The Daily round.</param>
    void SaveProgress(GameRound round);

    /// <summary>
    /// Records a Daily round that ran to the end of its timer and moves the streak.
    /// </summary>
    /// <param name="round">The ended Daily round.</param>
    /// <returns>The recorded result and the streak after it.</returns>
    Task<DailyCompletion> CompleteAsync(GameRound round);

    /// <summary>
    /// Records a Daily round the player quit: the attempt stays spent with the score so far, and the streak does not
    /// move.
    /// </summary>
    /// <param name="round">The quit Daily round.</param>
    /// <returns>A task that completes when the result is stored.</returns>
    Task QuitAsync(GameRound round);

    /// <summary>
    /// Gets a board's best Daily attempts, highest score first.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <param name="count">The maximum number of attempts.</param>
    /// <returns>The best attempts.</returns>
    Task<IReadOnlyList<DailyResult>> GetTopAsync(GameMode board, int count);

    /// <summary>
    /// Waits until every queued write has been stored.
    /// </summary>
    /// <returns>A task that completes when the queue is empty.</returns>
    Task FlushAsync();
}
