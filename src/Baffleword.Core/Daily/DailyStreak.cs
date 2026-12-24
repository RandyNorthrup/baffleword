// <copyright file="DailyStreak.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Daily;

using System.Globalization;

/// <summary>
/// The Daily streak: consecutive local days with at least one completed Daily, the best streak ever, and the date of
/// the last completed Daily. Immutable; <see cref="Complete"/> gives the streak after one more completed Daily.
/// </summary>
/// <remarks>
/// <para>
/// A Daily counts for its own date (the date its board belongs to), not the date it ended on, so a Daily started just
/// before midnight and finished after it still counts for the day it started. A missed day breaks the streak: the
/// stored <see cref="Current"/> stays as it was until the next completion starts a new run, and
/// <see cref="CurrentOn"/> reports 0 from the second day after the last completion.
/// </para>
/// <para>
/// A clock set backwards never awards or breaks a streak. Completing a Daily dated before <see cref="LastCompleted"/>
/// (only possible with a clock behind the last Daily played) changes nothing, and on such a date
/// <see cref="CurrentOn"/> still reports the streak as alive.
/// </para>
/// </remarks>
public readonly record struct DailyStreak
{
    /// <summary>
    /// The best-value achievement counter the best streak is reported to (On a Roll).
    /// </summary>
    public const string BestStreakCounter = "daily.best-streak";

    /// <summary>
    /// Initializes a new instance of the <see cref="DailyStreak"/> struct.
    /// </summary>
    /// <param name="current">The length of the run that ends at <paramref name="lastCompleted"/>.</param>
    /// <param name="best">The longest run ever; at least <paramref name="current"/>.</param>
    /// <param name="lastCompleted">The date of the last completed Daily, or <see langword="null"/> for none.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A count is negative, the best is below the current run, or the counts and the date disagree (a run needs a date,
    /// and a date needs a run).
    /// </exception>
    public DailyStreak(int current, int best, DateOnly? lastCompleted)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(current);
        ArgumentOutOfRangeException.ThrowIfLessThan(best, current);
        if ((lastCompleted is null) != (current == 0))
        {
            throw new ArgumentOutOfRangeException(
                nameof(current),
                current,
                string.Create(CultureInfo.InvariantCulture, $"A streak of {current} days needs a last completed date exactly when it is longer than zero."));
        }

        Current = current;
        Best = best;
        LastCompleted = lastCompleted;
    }

    /// <summary>
    /// Gets the streak of a player who has never completed a Daily.
    /// </summary>
    public static DailyStreak None => default;

    /// <summary>
    /// Gets the length of the run of consecutive days that ends at <see cref="LastCompleted"/>.
    /// </summary>
    public int Current { get; }

    /// <summary>
    /// Gets the longest run ever.
    /// </summary>
    public int Best { get; }

    /// <summary>
    /// Gets the date of the last completed Daily, or <see langword="null"/> when none has been completed.
    /// </summary>
    public DateOnly? LastCompleted { get; }

    /// <summary>
    /// Gets the streak after completing the Daily of <paramref name="date"/>.
    /// </summary>
    /// <param name="date">The completed Daily's date (its board's date, not the moment it ended).</param>
    /// <returns>
    /// The same streak for a date already counted or an earlier one (a clock set back); one day longer for the day
    /// after <see cref="LastCompleted"/>; a new run of 1 after a missed day. The best never goes down.
    /// </returns>
    public DailyStreak Complete(DateOnly date)
    {
        if (LastCompleted is not { } last)
        {
            return new DailyStreak(1, Math.Max(Best, 1), date);
        }

        int days = date.DayNumber - last.DayNumber;
        if (days <= 0)
        {
            return this;
        }

        int current = days == 1 ? Current + 1 : 1;
        return new DailyStreak(current, Math.Max(Best, current), date);
    }

    /// <summary>
    /// Gets the streak as it stands on a day: the current run while it can still continue (its last day is today or
    /// yesterday, or later than today on a clock set back), otherwise 0.
    /// </summary>
    /// <param name="today">The player's local date.</param>
    /// <returns>The live streak.</returns>
    public int CurrentOn(DateOnly today) =>
        LastCompleted is { } last && today.DayNumber - last.DayNumber <= 1 ? Current : 0;

    /// <summary>
    /// Gets a value indicating whether a day's date is earlier than the last completed Daily: the clock is behind, so
    /// completing that day's Daily will not change the streak.
    /// </summary>
    /// <param name="today">The player's local date.</param>
    /// <returns><see langword="true"/> if <paramref name="today"/> is before <see cref="LastCompleted"/>.</returns>
    public bool IsClockBehind(DateOnly today) => LastCompleted is { } last && today < last;
}
