// <copyright file="DailyAchievementTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Achievements;

using AwesomeAssertions;
using Baffleword.Core.Achievements;
using Baffleword.Core.Daily;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Baffleword.Core.Setup;
using Baffleword.Core.Tests.Daily;
using Xunit;

/// <summary>
/// The eight M4 achievements (ACHIEVEMENTS.md, Modes and Secret): Daily Bread, the four On a Roll tiers, Daily Devotion,
/// Sharing Is Caring and the secret Night Owl. Round events come from a finished round; the streak is reported by the
/// Daily records. A quit round raises nothing.
/// </summary>
public sealed class DailyAchievementTests
{
    private static readonly GameStatistics _stats = new() { TotalRoundsPlayed = 3, RankedRoundsPlayed = 3 };
    private static readonly DateOnly _date = new(2026, 10, 20);

    [Fact]
    public void DailyBread_UnlocksWhenADailyIsPlayedToTheEndOfItsTimer()
    {
        GameRound daily = Finished(GameSetup.Daily(GameMode.Standard, _date), found: 1, total: 40);

        Unlocked(daily).Should().Contain("daily.first");
    }

    [Fact]
    public void DailyBread_DoesNotUnlockForADailyStillBeingPlayed_OrQuit()
    {
        GameRound quit = Unfinished(GameSetup.Daily(GameMode.Standard, _date), found: 20, total: 40);

        Unlocked(quit).Should().NotContain(["daily.first", "daily.half-board", "secret.night-owl"]);
    }

    [Theory]
    [InlineData(20, 40, true)]
    [InlineData(19, 40, false)]
    [InlineData(40, 40, true)]
    [InlineData(1, 3, false)]
    public void DailyDevotion_NeedsHalfTheBoard(int found, int total, bool unlocks)
    {
        GameRound daily = Finished(GameSetup.Daily(GameMode.BigBoard, _date), found, total);

        Unlocked(daily).Contains("daily.half-board").Should().Be(unlocks, $"{found} of {total} words");
    }

    [Fact]
    public void DailyDevotion_IsForTheDaily_NotATournamentRound()
    {
        GameRound tournament = Finished(GameSetup.Tournament(GameMode.Standard), found: 30, total: 40);

        Unlocked(tournament).Should().NotContain(["daily.first", "daily.half-board"]);
    }

    [Theory]
    [InlineData(23, 59, false)]
    [InlineData(0, 0, true)]
    [InlineData(2, 15, true)]
    [InlineData(3, 59, true)]
    [InlineData(4, 0, false)]
    [InlineData(12, 0, false)]
    public void NightOwl_IsForADailyStartedBetweenMidnightAndFourOnThePlayersClock(int hour, int minute, bool unlocks)
    {
        // The player is in UTC+9: their midnight is 15:00 UTC the day before.
        TimeZoneInfo tokyo = TestZones.Fixed(9);
        var localStart = new DateTimeOffset(2026, 10, 20, hour, minute, 0, TimeSpan.FromHours(9));
        var clock = new ManualTimeProvider(localStart.ToUniversalTime(), tokyo);
        var round = new GameRound(AchievementTestData.Board(), GameSetup.Daily(GameMode.Standard, _date), clock);
        round.AddWordResult(new WordResult("CAT", WordStatus.Valid, 1));
        round.TotalPossibleWords = 50;
        clock.Advance(TimeSpan.FromMinutes(3));

        round.StartedAtLocal.Hour.Should().Be(hour);
        Unlocked(round).Contains("secret.night-owl").Should().Be(unlocks, $"started at {hour:00}:{minute:00} local time");
    }

    [Fact]
    public void NightOwl_NeedsADaily()
    {
        var clock = new ManualTimeProvider(new DateTimeOffset(2026, 10, 20, 1, 0, 0, TimeSpan.Zero));
        var round = new GameRound(AchievementTestData.Board(), GameSetup.Tournament(GameMode.Standard), clock);
        clock.Advance(TimeSpan.FromMinutes(3));

        Unlocked(round).Should().NotContain("secret.night-owl");
    }

    [Theory]
    [InlineData(2, new string[0])]
    [InlineData(3, new[] { "daily.streak.bronze" })]
    [InlineData(7, new[] { "daily.streak.bronze", "daily.streak.silver" })]
    [InlineData(30, new[] { "daily.streak.bronze", "daily.streak.silver", "daily.streak.gold" })]
    [InlineData(100, new[] { "daily.streak.bronze", "daily.streak.silver", "daily.streak.gold", "daily.streak.platinum" })]
    public void OnARoll_UnlocksItsTiersAtThreeSevenThirtyAndAHundredDays(int best, string[] expected)
    {
        AchievementService sut = AchievementTestData.Service();

        IReadOnlyList<Achievement> unlocked = sut.RecordBest(DailyStreak.BestStreakCounter, best);

        unlocked.Select(a => a.Key).Should().Equal(expected);
        sut.GetCounterValue(DailyStreak.BestStreakCounter).Should().Be(best);
    }

    [Fact]
    public void OnARoll_FollowsTheBestStreak_SoABrokenRunNeverTakesATierBack()
    {
        AchievementService sut = AchievementTestData.Service();
        sut.RecordBest(DailyStreak.BestStreakCounter, 7);

        IReadOnlyList<Achievement> afterBreak = sut.RecordBest(DailyStreak.BestStreakCounter, 1);

        afterBreak.Should().BeEmpty();
        sut.GetCounterValue(DailyStreak.BestStreakCounter).Should().Be(7);
        sut.GetAllAchievements().Where(a => a.Key.StartsWith("daily.streak.", StringComparison.Ordinal) && a.IsUnlocked)
            .Select(a => a.Key).Should().Equal("daily.streak.bronze", "daily.streak.silver");
    }

    [Fact]
    public void SharingIsCaring_UnlocksTheFirstTimeABoardCodeIsPlayed()
    {
        GameRound coded = Finished(GameSetup.Tournament(GameMode.SuperBoard, new BoardSeed(77UL)), found: 1, total: 40);

        Unlocked(coded).Should().Contain("seeded.shared");
    }

    [Fact]
    public void SharingIsCaring_IsNotForAFreshBoard_APractice_OrAQuitCodeRound()
    {
        Unlocked(Finished(GameSetup.Tournament(GameMode.Standard), 1, 40)).Should().NotContain("seeded.shared");
        Unlocked(Finished(GameSetup.Practice(GameMode.Standard, new BoardSeed(77UL)), 1, 40)).Should().NotContain("seeded.shared", "no code was typed for a Practice");
        Unlocked(Unfinished(GameSetup.Tournament(GameMode.Standard, new BoardSeed(77UL)), 1, 40)).Should().NotContain("seeded.shared");
    }

    [Fact]
    public void TheM4Achievements_AreListed_AndTheirCountersAreShipped()
    {
        AchievementService sut = AchievementTestData.Service();
        string[] keys = ["daily.first", "daily.streak.bronze", "daily.streak.silver", "daily.streak.gold", "daily.streak.platinum", "daily.half-board", "seeded.shared", "secret.night-owl"];

        sut.GetAllAchievements().Select(a => a.Key).Should().Contain(keys);
        foreach (string counter in new[] { RoundEvents.DailiesCompleted, RoundEvents.DailyHalfBoards, RoundEvents.DailyNightPlays, RoundEvents.SharedBoardsPlayed })
        {
            RoundEvents.AllCounters.Should().Contain(counter);
            AchievementCatalog.Default.FindCounter(counter)!.Kind.Should().Be(CounterKind.Total);
        }

        AchievementCatalog.Default.FindCounter(DailyStreak.BestStreakCounter)!.Kind.Should().Be(CounterKind.Best);
    }

    private static GameRound Finished(GameSetup setup, int found, int total)
    {
        GameRound round = Unfinished(setup, found, total, out ManualTimeProvider clock);
        clock.Advance(setup.TimerDuration ?? TimeSpan.Zero);
        round.IsOutOfTime.Should().BeTrue();
        return round;
    }

    private static GameRound Unfinished(GameSetup setup, int found, int total) => Unfinished(setup, found, total, out _);

    private static GameRound Unfinished(GameSetup setup, int found, int total, out ManualTimeProvider clock)
    {
        clock = new ManualTimeProvider(new DateTimeOffset(2026, 10, 20, 18, 0, 0, TimeSpan.Zero));
        int size = setup.Board switch
        {
            GameMode.BigBoard => 5,
            GameMode.SuperBoard => 6,
            _ => 4,
        };
        var round = new GameRound(AchievementTestData.Board(size), setup, clock) { TotalPossibleWords = total };
        for (int i = 0; i < found; i++)
        {
            round.AddWordResult(new WordResult("WORD" + i.ToString(System.Globalization.CultureInfo.InvariantCulture), WordStatus.Valid, 1));
        }

        return round;
    }

    private static List<string> Unlocked(GameRound round) =>
        [.. AchievementTestData.Service().CheckAchievements(round, _stats).Select(a => a.Key)];
}
