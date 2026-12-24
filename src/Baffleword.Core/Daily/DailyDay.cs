// <copyright file="DailyDay.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Daily;

using Baffleword.Core.Models;

/// <summary>
/// One day of Dailies as the player stands: the attempts already spent and the streak.
/// </summary>
/// <param name="Date">The day.</param>
/// <param name="Results">The attempts spent on that day, at most one per board.</param>
/// <param name="Streak">The stored streak.</param>
public sealed record DailyDay(DateOnly Date, IReadOnlyList<DailyResult> Results, DailyStreak Streak)
{
    /// <summary>
    /// Gets the live streak on this day (<see cref="DailyStreak.CurrentOn"/>).
    /// </summary>
    public int CurrentStreak => Streak.CurrentOn(Date);

    /// <summary>
    /// Gets a value indicating whether the clock is behind the last completed Daily, so this day's Dailies will not
    /// change the streak (<see cref="DailyStreak.IsClockBehind"/>).
    /// </summary>
    public bool IsClockBehind => Streak.IsClockBehind(Date);

    /// <summary>
    /// Gets the attempt spent on a board this day, if any.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <returns>The attempt, or <see langword="null"/> while that Daily is unplayed.</returns>
    public DailyResult? ResultFor(GameMode board) => Results.FirstOrDefault(result => result.Board == board);
}
