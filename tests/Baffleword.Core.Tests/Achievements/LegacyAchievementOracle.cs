// <copyright file="LegacyAchievementOracle.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Achievements;

using Baffleword.Core.Models;

/// <summary>
/// The pre-M2 integer switch, copied verbatim from AchievementService (v1.5.7), as the reference the
/// data-driven evaluation must match for achievements 1–26. Do not edit.
/// </summary>
internal static class LegacyAchievementOracle
{
    private const int SpeedDemonWindowSeconds = 60;
    private const int QuickDrawWindowSeconds = 5;

    /// <summary>
    /// Gets the 26 original achievements as (Id, Name, Description).
    /// </summary>
    public static IReadOnlyList<(int Id, string Name, string Description)> Definitions { get; } =
    [
        (1, "First Words", "Complete your first round"),
        (2, "Word Hoarder", "Find 20 words in a single round"),
        (3, "Linguist", "Find 30 words in a single round"),
        (4, "Centurion", "Score 100+ points in a single round"),
        (5, "Double Century", "Score 200+ points in a single round"),
        (6, "Long Word", "Find a word with 7+ letters"),
        (7, "Monster Word", "Find a word with 8+ letters"),
        (8, "Speed Demon", "Find 10 words in the first minute"),
        (9, "Perfectionist", "Find 50%+ of all possible words"),
        (10, "Completionist", "Find 75%+ of all possible words"),
        (11, "Dedicated", "Play 10 rounds"),
        (12, "Veteran", "Play 50 rounds"),
        (13, "Marathon", "Play 100 rounds"),
        (14, "High Roller", "Achieve a new personal best score"),
        (15, "Quick Draw", "Submit a valid word within 5 seconds"),
        (16, "Vocabulary Builder", "Find 500 words (lifetime)"),
        (17, "Word Scholar", "Find 1000 words (lifetime)"),
        (18, "Streak Master", "Find 5 valid words in a row"),
        (19, "No Mistakes", "Complete a round with no invalid submissions"),
        (20, "Qu Master", "Find 3 words containing \"Qu\" in one round"),
        (21, "Big Thinker", "Complete a Big Board round"),
        (22, "Super Solver", "Complete a Super Board round"),
        (23, "Big Score", "Score 150+ points in a Big Board round"),
        (24, "Super Score", "Score 150+ points in a Super Board round"),
        (25, "Big Word Finder", "Find 25 words in a Big Board round"),
        (26, "Super Word Finder", "Find 25 words in a Super Board round"),
    ];

    public static bool IsConditionMet(int achievementId, GameRound round, GameStatistics stats)
    {
        return achievementId switch
        {
            1 => stats.TotalRoundsPlayed >= 1,                                      // First Words
            2 => round.ValidWordCount >= 20,                                         // Word Hoarder
            3 => round.ValidWordCount >= 30,                                         // Linguist
            4 => round.Score >= 100,                                                 // Centurion
            5 => round.Score >= 200,                                                 // Double Century
            6 => HasWordOfLength(round, 7),                                          // Long Word
            7 => HasWordOfLength(round, 8),                                          // Monster Word
            8 => CountValidWordsWithinSeconds(round, SpeedDemonWindowSeconds) >= 10, // Speed Demon
            9 => round.CompletionPercentage >= 50.0,                                 // Perfectionist
            10 => round.CompletionPercentage >= 75.0,                                // Completionist
            11 => stats.TotalRoundsPlayed >= 10,                                     // Dedicated
            12 => stats.TotalRoundsPlayed >= 50,                                     // Veteran
            13 => stats.TotalRoundsPlayed >= 100,                                    // Marathon
            14 => IsNewPersonalBest(round, stats),                                   // High Roller
            15 => CountValidWordsWithinSeconds(round, QuickDrawWindowSeconds) >= 1,  // Quick Draw
            16 => stats.TotalWordsFound >= 500,                                     // Vocabulary Builder
            17 => stats.TotalWordsFound >= 1000,                                    // Word Scholar
            18 => HasConsecutiveValidStreak(round, 5),                               // Streak Master
            19 => round.InvalidSubmissionCount == 0 && round.ValidWordCount > 0,     // No Mistakes
            20 => CountQuWords(round) >= 3,                                          // Qu Master
            21 => round.Mode == GameMode.BigBoard && stats.TotalRoundsPlayed >= 1,  // Big Thinker
            22 => round.Mode == GameMode.SuperBoard && stats.TotalRoundsPlayed >= 1, // Super Solver
            23 => round.Mode == GameMode.BigBoard && round.Score >= 150,            // Big Score
            24 => round.Mode == GameMode.SuperBoard && round.Score >= 150,       // Super Score
            25 => round.Mode == GameMode.BigBoard && round.ValidWordCount >= 25,    // Big Word Finder
            26 => round.Mode == GameMode.SuperBoard && round.ValidWordCount >= 25, // Super Word Finder
            _ => false,
        };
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

    private static int CountValidWordsWithinSeconds(GameRound round, int seconds)
    {
        TimeSpan window = TimeSpan.FromSeconds(seconds);
        return round.SubmittedWords.Count(w =>
            w.Status == WordStatus.Valid && w.ElapsedPlayTime <= window);
    }

    private static bool IsNewPersonalBest(GameRound round, GameStatistics stats)
    {
        return stats.TotalRoundsPlayed >= 2 && round.Score > stats.HighestRoundScore;
    }
}
