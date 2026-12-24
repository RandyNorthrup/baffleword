// <copyright file="DailyServiceTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Daily;

using AwesomeAssertions;
using Baffleword.Core.Daily;
using Baffleword.Core.Models;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// The Daily on the player's local clock: today's date and the countdown across clock changes, one attempt per board
/// per day (spent at the start, kept through quitting and restarting), the score saved as the round goes, and the
/// streak through midnight, clock changes and a clock set backwards.
/// </summary>
public sealed class DailyServiceTests
{
    private static readonly DateOnly _tuesday = new(2026, 10, 20);

    private readonly InMemoryDailyRepository _repository = new();

    [Theory]
    [InlineData(14, 2026, 10, 21)]
    [InlineData(0, 2026, 10, 20)]
    [InlineData(-11, 2026, 10, 20)]
    [InlineData(-12, 2026, 10, 19)]
    public void Today_IsThePlayersLocalDate(int offsetHours, int year, int month, int day)
    {
        // 11:30 UTC on October 20 is already October 21 in UTC+14 and still October 19 at UTC-12.
        DailyService sut = Service(new ManualTimeProvider(new DateTimeOffset(2026, 10, 20, 11, 30, 0, TimeSpan.Zero), TestZones.Fixed(offsetHours)));

        sut.Today.Should().Be(new DateOnly(year, month, day));
    }

    [Fact]
    public void TheCountdown_RunsToTheNextLocalMidnight()
    {
        DailyService sut = Service(new ManualTimeProvider(new DateTimeOffset(2026, 10, 20, 19, 47, 51, TimeSpan.Zero)));

        sut.TimeUntilNextDaily.Should().Be(new TimeSpan(4, 12, 9));
    }

    [Fact]
    public void OnTheNightTheClocksGoBack_TheDayHasAnExtraHour()
    {
        // November 1, 2026 in the Eastern test zone: 00:30 daylight time is 04:30 UTC, and the next midnight (standard
        // time) is 05:00 UTC on November 2: 24.5 hours, not 23.5.
        var clock = new ManualTimeProvider(new DateTimeOffset(2026, 11, 1, 4, 30, 0, TimeSpan.Zero), TestZones.Eastern);
        DailyService sut = Service(clock);

        sut.Today.Should().Be(new DateOnly(2026, 11, 1));
        sut.TimeUntilNextDaily.Should().Be(TimeSpan.FromHours(24.5));
    }

    [Fact]
    public void OnTheNightTheClocksGoForward_TheDayIsAnHourShort()
    {
        // March 8, 2026: 00:30 standard time is 05:30 UTC; the next midnight (daylight time) is 04:00 UTC on March 9.
        var clock = new ManualTimeProvider(new DateTimeOffset(2026, 3, 8, 5, 30, 0, TimeSpan.Zero), TestZones.Eastern);
        DailyService sut = Service(clock);

        sut.Today.Should().Be(new DateOnly(2026, 3, 8));
        sut.TimeUntilNextDaily.Should().Be(TimeSpan.FromHours(22.5));
    }

    [Fact]
    public void WhenAClockChangeSkipsMidnight_TheNewDayStartsAtTheFirstLocalTimeThatExists()
    {
        // In the midnight test zone, September 6, 2026 starts at 01:00 local: the clock goes from 23:59:59 to 01:00.
        var clock = new ManualTimeProvider(new DateTimeOffset(2026, 9, 6, 3, 30, 0, TimeSpan.Zero), TestZones.MidnightChange);
        DailyService sut = Service(clock);

        sut.Today.Should().Be(new DateOnly(2026, 9, 5), "it is 23:30 on September 5");
        sut.TimeUntilNextDaily.Should().Be(TimeSpan.FromMinutes(30));
        DailyService.NextMidnight(clock.GetUtcNow(), TestZones.MidnightChange)
            .Should().Be(new DateTimeOffset(2026, 9, 6, 1, 0, 0, TimeSpan.FromHours(-3)));

        clock.Advance(TimeSpan.FromMinutes(30));
        sut.Today.Should().Be(new DateOnly(2026, 9, 6));
    }

    [Fact]
    public void WhenAClockChangeRepeatsMidnight_TheNewDayStartsAtTheFirstOne()
    {
        // In the midnight test zone, April 4, 2027 repeats 00:00-01:00: the date changes at the first midnight, 03:00 UTC.
        DateTimeOffset next = DailyService.NextMidnight(new DateTimeOffset(2027, 4, 3, 22, 0, 0, TimeSpan.FromHours(-3)), TestZones.MidnightChange);

        next.Should().Be(new DateTimeOffset(2027, 4, 4, 0, 0, 0, TimeSpan.FromHours(-3)));
    }

    [Fact]
    public async Task ADaily_HasOneAttempt_SpentWhenItStarts()
    {
        DailyService sut = Service(Clock(_tuesday, 18));
        GameSetup daily = GameSetup.Daily(GameMode.Standard, _tuesday);

        (await sut.TryBeginAsync(daily)).Should().BeTrue();
        (await sut.TryBeginAsync(daily)).Should().BeFalse("the attempt is already spent");
        (await sut.TryBeginAsync(GameSetup.Daily(GameMode.BigBoard, _tuesday))).Should().BeTrue("each board has its own attempt");

        DailyResult started = _repository.Find(_tuesday, GameMode.Standard)!;
        started.Outcome.Should().Be(DailyOutcome.Started);
        started.Seed.Should().Be(daily.BoardSeed!.Value);
        started.StartedAtUtc.Should().Be(new DateTime(2026, 10, 20, 18, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public async Task QuittingAndRestartingTheGame_NeverBringsTheDailyBack()
    {
        var clock = Clock(_tuesday, 18);
        DailyService first = Service(clock);
        GameSetup daily = GameSetup.Daily(GameMode.Standard, _tuesday);
        await first.TryBeginAsync(daily);
        GameRound round = Round(daily, clock, ("STAR", 1), ("STAIN", 2));

        await first.QuitAsync(round);
        DailyService afterRestart = Service(clock);

        (await afterRestart.TryBeginAsync(daily)).Should().BeFalse("a restart does not reroll or retry a Daily");
        DailyDay day = await afterRestart.GetDayAsync(_tuesday);
        DailyResult quit = day.ResultFor(GameMode.Standard)!;
        quit.Outcome.Should().Be(DailyOutcome.Quit);
        quit.Score.Should().Be(3, "quitting keeps the score so far");
        quit.WordsFound.Should().Be(2);
        quit.LongestWord.Should().Be("STAIN");
        day.Streak.Should().Be(DailyStreak.None, "only a Daily played to the end counts toward the streak");
    }

    [Fact]
    public async Task CompletingADaily_RecordsIt_AndMovesTheStreak()
    {
        var clock = Clock(_tuesday, 18);
        DailyService sut = Service(clock);
        GameSetup daily = GameSetup.Daily(GameMode.Standard, _tuesday);
        await sut.TryBeginAsync(daily);
        GameRound round = Round(daily, clock, ("STAIN", 2));
        round.TotalPossibleWords = 40;
        clock.Advance(TimeSpan.FromMinutes(3));

        DailyCompletion completion = await sut.CompleteAsync(round);

        completion.Recorded.Should().BeTrue();
        completion.Result.Outcome.Should().Be(DailyOutcome.Completed);
        completion.Result.FinishedAtUtc.Should().Be(new DateTime(2026, 10, 20, 18, 3, 0, DateTimeKind.Utc));
        completion.Streak.Should().Be(new DailyStreak(1, 1, _tuesday));
        completion.CurrentStreak.Should().Be(1);
        completion.ShareText.Should().StartWith("Baffleword Daily 2026-10-20");
    }

    [Fact]
    public async Task ACompletion_SaysWhetherItGrewTheStreak_SoASecondDailyTheSameDayDoesNot()
    {
        var clock = Clock(_tuesday, 18);
        DailyService sut = Service(clock);
        GameSetup standard = GameSetup.Daily(GameMode.Standard, _tuesday);
        GameSetup big = GameSetup.Daily(GameMode.BigBoard, _tuesday);
        await sut.TryBeginAsync(standard);
        DailyCompletion first = await sut.CompleteAsync(Round(standard, clock, ("STAIN", 2)));
        await sut.TryBeginAsync(big);

        DailyCompletion second = await sut.CompleteAsync(Round(big, clock, ("STAR", 1)));

        first.StreakGrew.Should().BeTrue("the day's first Daily played to the end grows the streak");
        second.Recorded.Should().BeTrue();
        second.StreakGrew.Should().BeFalse("the streak already counts today");
        second.CurrentStreak.Should().Be(1);
    }

    [Fact]
    public async Task AFinishedDaily_IsNeverRecordedTwice()
    {
        var clock = Clock(_tuesday, 18);
        DailyService sut = Service(clock);
        GameSetup daily = GameSetup.Daily(GameMode.Standard, _tuesday);
        await sut.TryBeginAsync(daily);
        GameRound round = Round(daily, clock, ("STAIN", 2));
        await sut.CompleteAsync(round);

        DailyCompletion again = await sut.CompleteAsync(Round(daily, clock, ("STAIN", 2), ("STAR", 1)));
        await sut.QuitAsync(Round(daily, clock));

        again.Recorded.Should().BeFalse();
        again.Streak.Should().Be(new DailyStreak(1, 1, _tuesday), "the streak moved once");
        _repository.Find(_tuesday, GameMode.Standard)!.Score.Should().Be(2, "the first result stands");
    }

    [Fact]
    public async Task TheScoreIsSaved_AsTheRoundIsPlayed_AndNeverAfterItsResult()
    {
        var clock = Clock(_tuesday, 18);
        DailyService sut = Service(clock);
        GameSetup daily = GameSetup.Daily(GameMode.SuperBoard, _tuesday);
        await sut.TryBeginAsync(daily);
        GameRound round = Round(daily, clock, ("STAIN", 2));
        round.TotalPossibleWords = 90;

        sut.SaveProgress(round);
        await sut.FlushAsync();
        _repository.Find(_tuesday, GameMode.SuperBoard)!.Should().Match<DailyResult>(r => r.Outcome == DailyOutcome.Started && r.Score == 2 && r.TotalWords == 90);

        round.AddWordResult(new WordResult("STAINS", WordStatus.Valid, 3));
        Task<DailyCompletion> completing = sut.CompleteAsync(round);
        sut.SaveProgress(Round(daily, clock));
        await completing;
        await sut.FlushAsync();

        DailyResult stored = _repository.Find(_tuesday, GameMode.SuperBoard)!;
        stored.Outcome.Should().Be(DailyOutcome.Completed);
        stored.Score.Should().Be(5, "a save queued after the result never undoes it");
    }

    [Fact]
    public async Task ADailyStartedBeforeMidnight_CountsForItsOwnDay_AndTheNextDaysDailiesStayOpen()
    {
        var clock = new ManualTimeProvider(new DateTimeOffset(2026, 10, 20, 23, 58, 0, TimeSpan.Zero));
        DailyService sut = Service(clock);
        await Complete(sut, clock, GameMode.Standard, _tuesday.AddDays(-1));
        GameSetup daily = GameSetup.Daily(GameMode.Standard, sut.Today);
        await sut.TryBeginAsync(daily);
        GameRound round = Round(daily, clock, ("STAR", 1));

        clock.Advance(TimeSpan.FromMinutes(3));
        DailyCompletion completion = await sut.CompleteAsync(round);

        sut.Today.Should().Be(_tuesday.AddDays(1), "the round ended on Wednesday");
        completion.Result.Date.Should().Be(_tuesday, "it is Tuesday's Daily");
        completion.Streak.Should().Be(new DailyStreak(2, 2, _tuesday));
        (await sut.GetDayAsync(sut.Today)).CurrentStreak.Should().Be(2, "Wednesday can still extend the run");
        (await sut.TryBeginAsync(GameSetup.Daily(GameMode.Standard, sut.Today))).Should().BeTrue("Wednesday's Daily is untouched");
    }

    [Fact]
    public async Task AClockChangeDuringARound_LeavesItsDateAlone()
    {
        // 01:58 daylight time on November 1 (Eastern): at 02:00 the clocks go back to 01:00 mid-round; the Daily still
        // belongs to November 1.
        var clock = new ManualTimeProvider(new DateTimeOffset(2026, 11, 1, 5, 58, 0, TimeSpan.Zero), TestZones.Eastern);
        DailyService sut = Service(clock);
        GameSetup daily = GameSetup.Daily(GameMode.BigBoard, sut.Today);
        await sut.TryBeginAsync(daily);
        GameRound round = Round(daily, clock, ("STAR", 1));

        clock.Advance(TimeSpan.FromMinutes(3));
        DailyCompletion completion = await sut.CompleteAsync(round);

        completion.Result.Date.Should().Be(new DateOnly(2026, 11, 1));
        sut.Today.Should().Be(new DateOnly(2026, 11, 1));
    }

    [Fact]
    public async Task AClockSetBackwards_NeitherBreaksNorAwardsTheStreak()
    {
        var clock = Clock(_tuesday.AddDays(-1), 18);
        DailyService sut = Service(clock);
        await Complete(sut, clock, GameMode.Standard, _tuesday.AddDays(-1));
        clock.SetUtcNow(new DateTimeOffset(2026, 10, 20, 18, 0, 0, TimeSpan.Zero));
        await Complete(sut, clock, GameMode.Standard, _tuesday);

        // The player sets the clock back five days, to a day they never played.
        clock.SetUtcNow(new DateTimeOffset(2026, 10, 15, 12, 0, 0, TimeSpan.Zero));
        DailyDay behind = await sut.GetDayAsync(sut.Today);
        behind.CurrentStreak.Should().Be(2, "a clock behind the last Daily never breaks the streak");
        behind.IsClockBehind.Should().BeTrue();

        DailyCompletion old = await Complete(sut, clock, GameMode.Standard, sut.Today);
        old.Recorded.Should().BeTrue("that day's Daily is still played and kept");
        old.Streak.Should().Be(new DailyStreak(2, 2, _tuesday), "but it never awards a streak");

        // Back on the real calendar, Wednesday continues the run.
        clock.SetUtcNow(new DateTimeOffset(2026, 10, 21, 18, 0, 0, TimeSpan.Zero));
        (await Complete(sut, clock, GameMode.Standard, sut.Today)).Streak.Should().Be(new DailyStreak(3, 3, _tuesday.AddDays(1)));
    }

    [Fact]
    public async Task AMissedDay_ShowsTheStreakAsZero_AndTheNextDailyStartsANewRun()
    {
        var clock = Clock(_tuesday.AddDays(-3), 18);
        DailyService sut = Service(clock);
        await Complete(sut, clock, GameMode.Standard, sut.Today);
        clock.SetUtcNow(new DateTimeOffset(2026, 10, 18, 18, 0, 0, TimeSpan.Zero));
        await Complete(sut, clock, GameMode.Standard, sut.Today);

        clock.SetUtcNow(new DateTimeOffset(2026, 10, 20, 18, 0, 0, TimeSpan.Zero));
        (await sut.GetDayAsync(sut.Today)).CurrentStreak.Should().Be(0, "Monday was missed");
        DailyCompletion next = await Complete(sut, clock, GameMode.SuperBoard, sut.Today);

        next.Streak.Should().Be(new DailyStreak(1, 2, _tuesday), "a new run starts, and the best is kept");
    }

    [Fact]
    public async Task OnlyADailySetup_HasAnAttempt()
    {
        DailyService sut = Service(Clock(_tuesday, 18));

        Func<Task> act = () => sut.TryBeginAsync(GameSetup.Tournament(GameMode.Standard));

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task TheTopDailies_OfABoard_AreItsBestAttempts()
    {
        var clock = Clock(_tuesday.AddDays(-2), 18);
        DailyService sut = Service(clock);
        await Complete(sut, clock, GameMode.Standard, sut.Today, ("STAR", 1));
        clock.SetUtcNow(new DateTimeOffset(2026, 10, 19, 18, 0, 0, TimeSpan.Zero));
        await Complete(sut, clock, GameMode.Standard, sut.Today, ("STAINS", 3), ("STAR", 1));
        await Complete(sut, clock, GameMode.BigBoard, sut.Today, ("STAINS", 9));

        IReadOnlyList<DailyResult> top = await sut.GetTopAsync(GameMode.Standard, 10);

        top.Select(r => (r.Date, r.Score)).Should().Equal((_tuesday.AddDays(-1), 4), (_tuesday.AddDays(-2), 1));
    }

    private static ManualTimeProvider Clock(DateOnly date, int hour) =>
        new(new DateTimeOffset(date.Year, date.Month, date.Day, hour, 0, 0, TimeSpan.Zero));

    private static GameRound Round(GameSetup setup, TimeProvider clock, params (string Word, int Points)[] words)
    {
        BoardCell[][] cells = [.. Enumerable.Range(0, 4).Select(r => Enumerable.Range(0, 4).Select(c => new BoardCell("A", r, c)).ToArray())];
        var round = new GameRound(new GameBoard(cells), setup, clock) { TotalPossibleWords = 50 };
        foreach ((string word, int points) in words)
        {
            round.AddWordResult(new WordResult(word, WordStatus.Valid, points));
        }

        return round;
    }

    private static async Task<DailyCompletion> Complete(DailyService sut, ManualTimeProvider clock, GameMode board, DateOnly date, params (string Word, int Points)[] words)
    {
        GameSetup daily = GameSetup.Daily(board, date);
        (await sut.TryBeginAsync(daily)).Should().BeTrue();
        return await sut.CompleteAsync(Round(daily, clock, words));
    }

    private DailyService Service(TimeProvider clock) => new(_repository, clock, NullLogger<DailyService>.Instance);
}
