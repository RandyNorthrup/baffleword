// <copyright file="RoundCheck.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Achievements;

/// <summary>
/// The per-round conditions an achievement can test when a round ends. Each one is a predicate in
/// <see cref="RoundPredicates"/>; its threshold comes from the catalog (<see cref="RoundCondition"/>).
/// </summary>
public enum RoundCheck
{
    /// <summary>
    /// A round was completed: the lifetime round count (which includes this round) is at least 1.
    /// </summary>
    RoundCompleted,

    /// <summary>
    /// At least <see cref="RoundCondition.Minimum"/> valid words were found in the round.
    /// </summary>
    ValidWords,

    /// <summary>
    /// The round scored at least <see cref="RoundCondition.Minimum"/> points.
    /// </summary>
    Score,

    /// <summary>
    /// A valid word with at least <see cref="RoundCondition.Minimum"/> letters was found.
    /// </summary>
    WordLength,

    /// <summary>
    /// At least <see cref="RoundCondition.Minimum"/> valid words were found within the first
    /// <see cref="RoundCondition.Seconds"/> seconds of active play (paused time excluded).
    /// </summary>
    ValidWordsWithin,

    /// <summary>
    /// At least <see cref="RoundCondition.Minimum"/> percent of the board's words were found.
    /// </summary>
    Completion,

    /// <summary>
    /// The round beat the best score of the earlier ranked rounds (and there was an earlier ranked round).
    /// </summary>
    PersonalBest,

    /// <summary>
    /// At least <see cref="RoundCondition.Minimum"/> valid words were submitted in a row.
    /// </summary>
    ValidStreak,

    /// <summary>
    /// The round had valid words and no invalid submissions.
    /// </summary>
    NoMistakes,

    /// <summary>
    /// At least <see cref="RoundCondition.Minimum"/> valid words contain "QU".
    /// </summary>
    QuWords,
}
