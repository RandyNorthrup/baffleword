// <copyright file="RoundPredicates.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Achievements;

using System.Collections.Frozen;
using Baffleword.Core.Models;

/// <summary>
/// The round predicates behind <see cref="RoundCheck"/>. Each takes the finished round, the lifetime
/// statistics (which already count this round) and the condition's thresholds.
/// </summary>
public static class RoundPredicates
{
    private static readonly FrozenDictionary<RoundCheck, Func<GameRound, GameStatistics, RoundCondition, bool>> _predicates =
        new Dictionary<RoundCheck, Func<GameRound, GameStatistics, RoundCondition, bool>>
        {
            [RoundCheck.RoundCompleted] = static (_, stats, _) => stats.TotalRoundsPlayed >= 1,
            [RoundCheck.ValidWords] = static (round, _, c) => round.ValidWordCount >= c.Minimum,
            [RoundCheck.Score] = static (round, _, c) => round.Score >= c.Minimum,
            [RoundCheck.WordLength] = static (round, _, c) => HasWordOfLength(round, c.Minimum),
            [RoundCheck.ValidWordsWithin] = static (round, _, c) => CountValidWordsWithinSeconds(round, c.Seconds) >= c.Minimum,
            [RoundCheck.Completion] = static (round, _, c) => round.CompletionPercentage >= c.Minimum,
            [RoundCheck.PersonalBest] = static (round, stats, _) => IsNewPersonalBest(round, stats),
            [RoundCheck.ValidStreak] = static (round, _, c) => HasConsecutiveValidStreak(round, c.Minimum),
            [RoundCheck.NoMistakes] = static (round, _, _) => round.InvalidSubmissionCount == 0 && round.ValidWordCount > 0,
            [RoundCheck.QuWords] = static (round, _, c) => CountQuWords(round) >= c.Minimum,
        }.ToFrozenDictionary();

    /// <summary>
    /// Gets every check that has a predicate.
    /// </summary>
    public static IReadOnlyCollection<RoundCheck> SupportedChecks => _predicates.Keys;

    /// <summary>
    /// Evaluates a condition against a finished round.
    /// </summary>
    /// <param name="condition">The condition.</param>
    /// <param name="round">The finished round.</param>
    /// <param name="statistics">The lifetime statistics, already counting this round.</param>
    /// <returns><see langword="true"/> if the round meets the condition; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The condition's check has no predicate.</exception>
    public static bool IsMet(RoundCondition condition, GameRound round, GameStatistics statistics)
    {
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentNullException.ThrowIfNull(round);
        ArgumentNullException.ThrowIfNull(statistics);

        if (!_predicates.TryGetValue(condition.Check, out Func<GameRound, GameStatistics, RoundCondition, bool>? predicate))
        {
            throw new ArgumentOutOfRangeException(nameof(condition), condition.Check, "No predicate for this round check.");
        }

        // The board and style filters come first, as in the original checks ("Big Board round and ...").
        return (condition.Board is not { } board || round.Mode == board)
            && (condition.Style is not { } style || round.Setup.Style == style)
            && predicate(round, statistics, condition);
    }

    private static bool HasWordOfLength(GameRound round, int minLength)
    {
        return round.SubmittedWords.Any(w =>
            w.Status == WordStatus.Valid && w.Word.Length >= minLength);
    }

    private static bool HasConsecutiveValidStreak(GameRound round, int requiredStreak)
    {
        int streak = 0;
        foreach (WordResult word in round.SubmittedWords)
        {
            if (word.Status == WordStatus.Valid)
            {
                streak++;
                if (streak >= requiredStreak)
                {
                    return true;
                }
            }
            else
            {
                streak = 0;
            }
        }

        return false;
    }

    private static int CountQuWords(GameRound round)
    {
        return round.SubmittedWords.Count(w =>
            w.Status == WordStatus.Valid &&
            w.Word.Contains("QU", StringComparison.OrdinalIgnoreCase));
    }

    // Counts valid words submitted within the first N seconds of active play (paused time excluded).
    private static int CountValidWordsWithinSeconds(GameRound round, int seconds)
    {
        TimeSpan window = TimeSpan.FromSeconds(seconds);
        return round.SubmittedWords.Count(w =>
            w.Status == WordStatus.Valid && w.ElapsedPlayTime <= window);
    }

    // A personal best needs an earlier ranked round to beat. The stats passed in already count the current round in
    // RankedRoundsPlayed, while HighestRoundScore still holds the best of the earlier ranked rounds. Unranked rounds
    // never set HighestRoundScore, so they are not rounds a personal best can be measured against.
    private static bool IsNewPersonalBest(GameRound round, GameStatistics stats)
    {
        return stats.RankedRoundsPlayed >= 2 && round.Score > stats.HighestRoundScore;
    }
}
