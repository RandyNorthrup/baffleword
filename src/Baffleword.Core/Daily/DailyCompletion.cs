// <copyright file="DailyCompletion.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Daily;

/// <summary>
/// A Daily round that ran to the end of its timer, as recorded: its result and the streak after it.
/// </summary>
/// <param name="Result">The completed attempt.</param>
/// <param name="Streak">The streak after the attempt.</param>
/// <param name="Recorded">
/// Whether this completion was stored now. <see langword="false"/> when the attempt had already finished, so nothing
/// (streak and achievements included) may count it again.
/// </param>
public sealed record DailyCompletion(DailyResult Result, DailyStreak Streak, bool Recorded)
{
    /// <summary>
    /// Gets the live streak to show with the result: the streak on the Daily's own date.
    /// </summary>
    public int CurrentStreak => Streak.CurrentOn(Result.Date);

    /// <summary>
    /// Gets a value indicating whether this completion grew the streak: the day's first Daily played to the end. A
    /// second one the same day leaves the streak where the first put it, so a streak milestone is reached once.
    /// </summary>
    public bool StreakGrew { get; init; }

    /// <summary>
    /// Gets the text to share (<see cref="DailyShareText"/>).
    /// </summary>
    public string ShareText => DailyShareText.Build(Result, CurrentStreak);
}
