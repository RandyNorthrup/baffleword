// <copyright file="DailyStreakTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Daily;

using AwesomeAssertions;
using Baffleword.Core.Daily;
using Xunit;

/// <summary>
/// The streak's arithmetic: consecutive local days with a completed Daily, the best run, a missed day starting a new
/// run, and a clock set backwards never awarding or breaking anything.
/// </summary>
public sealed class DailyStreakTests
{
    private static readonly DateOnly _monday = new(2026, 10, 19);

    [Fact]
    public void TheFirstCompletedDaily_StartsAStreakOfOne()
    {
        DailyStreak streak = DailyStreak.None.Complete(_monday);

        streak.Should().Be(new DailyStreak(1, 1, _monday));
        streak.CurrentOn(_monday).Should().Be(1);
    }

    [Fact]
    public void ConsecutiveDays_GrowTheStreak_AndTheBest()
    {
        DailyStreak streak = DailyStreak.None;
        for (int day = 0; day < 5; day++)
        {
            streak = streak.Complete(_monday.AddDays(day));
        }

        streak.Should().Be(new DailyStreak(5, 5, _monday.AddDays(4)));
    }

    [Fact]
    public void MoreDailiesTheSameDay_CountOnce()
    {
        DailyStreak streak = DailyStreak.None.Complete(_monday).Complete(_monday).Complete(_monday);

        streak.Should().Be(new DailyStreak(1, 1, _monday), "the 4x4, 5x5 and 6x6 Dailies of one day are one day of streak");
    }

    [Fact]
    public void AMissedDay_StartsANewRun_AndKeepsTheBest()
    {
        DailyStreak streak = DailyStreak.None.Complete(_monday).Complete(_monday.AddDays(1)).Complete(_monday.AddDays(2));

        DailyStreak afterGap = streak.Complete(_monday.AddDays(4));

        afterGap.Should().Be(new DailyStreak(1, 3, _monday.AddDays(4)));
    }

    [Fact]
    public void TheStreak_StaysAlive_UntilTheEndOfTheNextDay_ThenShowsZero()
    {
        DailyStreak streak = DailyStreak.None.Complete(_monday).Complete(_monday.AddDays(1));

        streak.CurrentOn(_monday.AddDays(1)).Should().Be(2, "today's Daily is done");
        streak.CurrentOn(_monday.AddDays(2)).Should().Be(2, "today's Daily can still extend it");
        streak.CurrentOn(_monday.AddDays(3)).Should().Be(0, "a whole day went by without a Daily");
        streak.Best.Should().Be(2);
    }

    [Fact]
    public void ADailyStartedBeforeMidnight_AndFinishedAfter_CountsForTheDayItStarted()
    {
        // The Daily's own date is what counts, not the moment it ended: Monday's Daily finished on Tuesday morning still
        // counts for Monday, and Tuesday's Daily then continues the run.
        DailyStreak sunday = DailyStreak.None.Complete(_monday.AddDays(-1));

        DailyStreak monday = sunday.Complete(_monday);
        DailyStreak tuesday = monday.Complete(_monday.AddDays(1));

        monday.Should().Be(new DailyStreak(2, 2, _monday));
        monday.CurrentOn(_monday.AddDays(1)).Should().Be(2, "on Tuesday the run is still alive");
        tuesday.Should().Be(new DailyStreak(3, 3, _monday.AddDays(1)));
    }

    [Fact]
    public void AClockSetBackwards_NeverAwardsAStreak()
    {
        // The player played Monday to Wednesday, then set the clock back to an unplayed day a week earlier.
        DailyStreak streak = DailyStreak.None.Complete(_monday).Complete(_monday.AddDays(1)).Complete(_monday.AddDays(2));

        DailyStreak afterOldDaily = streak.Complete(_monday.AddDays(-7));

        afterOldDaily.Should().Be(streak, "an earlier day's Daily neither extends nor restarts the streak");
    }

    [Fact]
    public void AClockSetBackwards_NeverBreaksAStreak()
    {
        DailyStreak streak = DailyStreak.None.Complete(_monday).Complete(_monday.AddDays(1));

        streak.CurrentOn(_monday.AddDays(-30)).Should().Be(2, "a clock behind the last Daily shows the streak as it stands");
        streak.IsClockBehind(_monday.AddDays(-30)).Should().BeTrue();
        streak.IsClockBehind(_monday.AddDays(1)).Should().BeFalse();
        streak.IsClockBehind(_monday.AddDays(2)).Should().BeFalse();

        // Back on the right date, the run continues as if nothing happened.
        streak.Complete(_monday.AddDays(2)).Should().Be(new DailyStreak(3, 3, _monday.AddDays(2)));
    }

    [Fact]
    public void ABackwardsClockThatFillsAMissedDay_DoesNotJoinTwoRuns()
    {
        // Monday and Wednesday were played, Tuesday was missed: setting the clock back to Tuesday afterwards and playing
        // it must not stitch the two runs into three days.
        DailyStreak streak = DailyStreak.None.Complete(_monday).Complete(_monday.AddDays(2));

        DailyStreak filled = streak.Complete(_monday.AddDays(1));

        filled.Should().Be(new DailyStreak(1, 1, _monday.AddDays(2)));
    }

    [Fact]
    public void AClockSetForward_ThenBack_KeepsTheDatesTheDailiesBelongTo()
    {
        // Forward to Friday and back to Tuesday: Friday's run is the stored one; Tuesday changes nothing; on the real
        // Saturday the run continues from Friday.
        DailyStreak monday = DailyStreak.None.Complete(_monday);
        DailyStreak friday = monday.Complete(_monday.AddDays(4));

        friday.Complete(_monday.AddDays(1)).Should().Be(friday);
        friday.Complete(_monday.AddDays(5)).Should().Be(new DailyStreak(2, 2, _monday.AddDays(5)));
    }

    [Fact]
    public void TheNoneStreak_IsZero_OnEveryDay()
    {
        DailyStreak.None.CurrentOn(_monday).Should().Be(0);
        DailyStreak.None.Best.Should().Be(0);
        DailyStreak.None.LastCompleted.Should().BeNull();
        DailyStreak.None.IsClockBehind(_monday).Should().BeFalse();
    }

    [Theory]
    [InlineData(-1, 0, false)]
    [InlineData(2, 1, true)]
    [InlineData(1, 1, false)]
    [InlineData(0, 3, true)]
    public void InconsistentStreaks_AreRefused(int current, int best, bool hasDate)
    {
        Action act = () => _ = new DailyStreak(current, best, hasDate ? _monday : null);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ALongRun_CrossesMonthsYearsAndLeapDays()
    {
        DailyStreak streak = DailyStreak.None;
        var start = new DateOnly(2027, 12, 1);
        for (int day = 0; day < 100; day++)
        {
            streak = streak.Complete(start.AddDays(day));
        }

        streak.Should().Be(new DailyStreak(100, 100, new DateOnly(2028, 3, 9)), "December to March, through New Year and February 29");
    }
}
