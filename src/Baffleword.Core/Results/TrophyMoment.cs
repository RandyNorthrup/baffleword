// <copyright file="TrophyMoment.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Results;

using System.Globalization;
using Baffleword.Core.Daily;

/// <summary>
/// A big moment, which opens the trophy stage in place of the award card: a ranked round first in its high-score table
/// (entering the top 50 is not one: it stays the award card's "New High Score!"), a Daily streak grown to 3, 7, 30 or
/// 100 days or a further multiple of 100 (the streak achievement tiers), an Arcade world cleared, or a new best Endless
/// score. Every other round's results are the award card.
/// </summary>
/// <param name="Kind">The kind of moment.</param>
/// <param name="Heading">The heading the trophy stage's ribbon carries, for example "7-Day Streak!".</param>
public sealed record TrophyMoment(TrophyMomentKind Kind, string Heading)
{
    private const int StreakCentury = 100;

    /// <summary>Gets the moment of a ranked round first in its high-score table.</summary>
    public static TrophyMoment FirstPlace { get; } = new(TrophyMomentKind.FirstPlace, "New Best Score!");

    /// <summary>Gets the moment of a new best Endless score.</summary>
    public static TrophyMoment EndlessBest { get; } = new(TrophyMomentKind.EndlessBest, "New Endless Best!");

    /// <summary>
    /// Gets whether a Daily streak of this many days is a milestone: 3, 7, 30, 100, or a further multiple of 100.
    /// </summary>
    /// <param name="days">The streak in days.</param>
    /// <returns><see langword="true"/> for a milestone.</returns>
    public static bool IsStreakMilestone(int days) => days is 3 or 7 or 30 || (days >= StreakCentury && days % StreakCentury == 0);

    /// <summary>
    /// Gets the moment of a Daily streak grown to a milestone.
    /// </summary>
    /// <param name="days">The streak in days.</param>
    /// <returns>The moment, headed for example "7-Day Streak!".</returns>
    public static TrophyMoment Streak(int days) => new(TrophyMomentKind.DailyStreak, string.Create(CultureInfo.InvariantCulture, $"{days}-Day Streak!"));

    /// <summary>
    /// Gets the moment of an Arcade world cleared.
    /// </summary>
    /// <param name="worldName">The world's name, for example "Verdant Meadow".</param>
    /// <returns>The moment, headed for example "Verdant Meadow Cleared!".</returns>
    public static TrophyMoment WorldCleared(string worldName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(worldName);
        return new TrophyMoment(TrophyMomentKind.WorldCleared, $"{worldName} Cleared!");
    }

    /// <summary>
    /// Gets the moment of an Arcade boss beaten, which is also its world cleared.
    /// </summary>
    /// <param name="bossName">The boss's name, for example "Mole King".</param>
    /// <returns>The moment, headed for example "Mole King Defeated!".</returns>
    public static TrophyMoment BossDefeated(string bossName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bossName);
        return new TrophyMoment(TrophyMomentKind.BossDefeated, $"{bossName} Defeated!");
    }

    /// <summary>
    /// Gets a classic round's big moment, if it has one: a Daily completion that grew the streak to a milestone, or a
    /// ranked round first in its high-score table.
    /// </summary>
    /// <param name="firstInTable">Whether the round's score is now first in its high-score table.</param>
    /// <param name="daily">The Daily completion, for a Daily played to the end; otherwise <see langword="null"/>.</param>
    /// <returns>The moment, or <see langword="null"/> when the results are the award card.</returns>
    public static TrophyMoment? ForRound(bool firstInTable, DailyCompletion? daily)
    {
        if (daily is { Recorded: true, StreakGrew: true } && IsStreakMilestone(daily.CurrentStreak))
        {
            return Streak(daily.CurrentStreak);
        }

        return firstInTable ? FirstPlace : null;
    }

    /// <summary>
    /// Gets an Endless run's big moment, if it has one: a score above the best before it.
    /// </summary>
    /// <param name="score">The run's score.</param>
    /// <param name="previousBest">The best Endless score before the run (0 before the first).</param>
    /// <returns>The moment, or <see langword="null"/> when the run didn't beat the best.</returns>
    public static TrophyMoment? ForEndless(int score, int previousBest) => score > 0 && score > previousBest ? EndlessBest : null;
}
