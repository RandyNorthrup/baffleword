// <copyright file="GameStatistics.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Models;

/// <summary>
/// Represents aggregate lifetime player statistics.
/// </summary>
public sealed class GameStatistics
{
    /// <summary>
    /// Gets or sets the total number of rounds played in the play styles read.
    /// </summary>
    public int TotalRoundsPlayed { get; set; }

    /// <summary>
    /// Gets or sets the number of ranked rounds played (every style but Casual and Custom) among them. Every round
    /// played before Casual and Custom existed was ranked.
    /// </summary>
    public int RankedRoundsPlayed { get; set; }

    /// <summary>
    /// Gets or sets the total score across all rounds read.
    /// </summary>
    public long TotalScore { get; set; }

    /// <summary>
    /// Gets or sets the highest score in a single round. Read across every play style it is the best ranked round:
    /// unranked rounds (Casual and Custom) have no ceiling on their score, so the personal-best achievement and the
    /// high-score tables stay comparable. Read for one style, it is that style's best.
    /// </summary>
    public int HighestRoundScore { get; set; }

    /// <summary>
    /// Gets or sets the total number of valid words found.
    /// </summary>
    public int TotalWordsFound { get; set; }

    /// <summary>
    /// Gets or sets the longest word ever found.
    /// </summary>
    public string LongestWordEver { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the best completion percentage achieved.
    /// </summary>
    public double BestCompletionPercentage { get; set; }

    /// <summary>
    /// Gets or sets the total play time.
    /// </summary>
    public TimeSpan TotalPlayTime { get; set; }
}
