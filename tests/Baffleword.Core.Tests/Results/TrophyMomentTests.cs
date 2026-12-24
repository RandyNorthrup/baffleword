// <copyright file="TrophyMomentTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Results;

using AwesomeAssertions;
using Baffleword.Core.Daily;
using Baffleword.Core.Models;
using Baffleword.Core.Results;
using Xunit;

/// <summary>
/// The big moments that open the trophy stage: first place in a ranked table (not a top-50 entry), a Daily
/// streak grown to 3, 7, 30 or 100 days or a further hundred (once: a second Daily the same day doesn't count again), an
/// Arcade world cleared, and a new best Endless score; everything else is the award card.
/// </summary>
public sealed class TrophyMomentTests
{
    private static readonly DateOnly _today = new(2026, 10, 20);

    [Theory]
    [InlineData(3, true)]
    [InlineData(7, true)]
    [InlineData(30, true)]
    [InlineData(100, true)]
    [InlineData(200, true)]
    [InlineData(1000, true)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(4, false)]
    [InlineData(14, false)]
    [InlineData(99, false)]
    [InlineData(101, false)]
    [InlineData(150, false)]
    public void TheStreakMilestones_Are3_7_30_100_AndEveryFurtherHundred(int days, bool milestone)
    {
        TrophyMoment.IsStreakMilestone(days).Should().Be(milestone);
    }

    [Fact]
    public void FirstPlaceInATable_IsABigMoment_AndATop50EntryAloneIsNot()
    {
        TrophyMoment.ForRound(firstInTable: true, daily: null).Should().Be(TrophyMoment.FirstPlace);
        TrophyMoment.FirstPlace.Heading.Should().Be("New Best Score!");
        TrophyMoment.ForRound(firstInTable: false, daily: null).Should().BeNull("entering the top 50 stays the award card's rosette label");
    }

    [Theory]
    [InlineData(3)]
    [InlineData(7)]
    [InlineData(30)]
    [InlineData(100)]
    [InlineData(300)]
    public void ADailyThatGrowsTheStreakToAMilestone_IsABigMoment(int days)
    {
        TrophyMoment? moment = TrophyMoment.ForRound(firstInTable: false, Completion(days, recorded: true, grew: true));

        moment.Should().NotBeNull();
        moment!.Kind.Should().Be(TrophyMomentKind.DailyStreak);
        moment.Heading.Should().Be($"{days}-Day Streak!");
    }

    [Theory]
    [InlineData(7, true, false)]
    [InlineData(7, false, true)]
    [InlineData(8, true, true)]
    public void ADailyThatReachesNoMilestoneNow_IsTheAwardCard(int days, bool recorded, bool grew)
    {
        TrophyMoment.ForRound(firstInTable: false, Completion(days, recorded, grew)).Should().BeNull();
    }

    [Fact]
    public void AWorldCleared_IsABigMoment_HeadedWithTheWorld()
    {
        TrophyMoment moment = TrophyMoment.WorldCleared("Verdant Meadow");

        moment.Kind.Should().Be(TrophyMomentKind.WorldCleared);
        moment.Heading.Should().Be("Verdant Meadow Cleared!");
    }

    [Theory]
    [InlineData(2400, 2399, true)]
    [InlineData(2400, 0, true)]
    [InlineData(2400, 2400, false)]
    [InlineData(1800, 2400, false)]
    [InlineData(0, 0, false)]
    public void ANewBestEndlessScore_IsABigMoment_AndATieIsNot(int score, int previousBest, bool moment)
    {
        TrophyMoment? found = TrophyMoment.ForEndless(score, previousBest);

        (found is not null).Should().Be(moment);
        if (moment)
        {
            found!.Heading.Should().Be("New Endless Best!");
        }
    }

    private static DailyCompletion Completion(int streak, bool recorded, bool grew)
    {
        var result = new DailyResult(
            _today,
            GameMode.Standard,
            DailySeed.For(_today, GameMode.Standard),
            DailyOutcome.Completed,
            40,
            12,
            50,
            "STRAIN",
            new DateTime(2026, 10, 20, 18, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 10, 20, 18, 3, 0, DateTimeKind.Utc));
        return new DailyCompletion(result, new DailyStreak(streak, streak, _today), recorded) { StreakGrew = grew };
    }
}
