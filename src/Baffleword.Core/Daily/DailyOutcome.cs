// <copyright file="DailyOutcome.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Daily;

/// <summary>
/// How a Daily attempt stands. The names are stored, so a member must never be renamed.
/// </summary>
public enum DailyOutcome
{
    /// <summary>
    /// The attempt is spent and the round is being played, or it was cut off (the game closed) with the score saved so
    /// far. It counts as the day's attempt but not toward the streak.
    /// </summary>
    Started,

    /// <summary>
    /// The round ran to the end of its timer. It counts toward the streak and the Daily achievements.
    /// </summary>
    Completed,

    /// <summary>
    /// The player quit the round. The score so far is kept, but it does not count toward the streak.
    /// </summary>
    Quit,
}
