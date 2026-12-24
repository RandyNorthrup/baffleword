// <copyright file="DailyRepositoryTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Tests;

using AwesomeAssertions;
using Baffleword.Core.Daily;
using Baffleword.Core.Models;
using Baffleword.Core.Setup;
using Baffleword.Data.Repositories;
using Baffleword.Data.Tests.Support;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// The Daily records on SQLite: one attempt per date and board, enforced by the table itself and kept across restarts;
/// updates only while an attempt is being played; a completed attempt and the streak saved together.
/// </summary>
public sealed class DailyRepositoryTests : IDisposable
{
    private static readonly DateOnly _date = new(2026, 10, 20);
    private static readonly DateTime _started = new(2026, 10, 20, 18, 0, 0, DateTimeKind.Utc);

    private readonly TempDatabase _file = new();
    private readonly List<BafflewordDatabase> _databases = [];

    public void Dispose()
    {
        foreach (BafflewordDatabase database in _databases)
        {
            database.Dispose();
        }

        _file.Dispose();
    }

    [Fact]
    public async Task AnAttempt_IsSpentOnce_PerDateAndBoard_EvenAfterARestart()
    {
        DailyRepository sut = await RepositoryAsync();

        (await sut.TryBeginAsync(Started(GameMode.Standard))).Should().BeTrue();
        (await sut.TryBeginAsync(Started(GameMode.Standard))).Should().BeFalse();
        (await sut.TryBeginAsync(Started(GameMode.BigBoard))).Should().BeTrue();
        (await sut.TryBeginAsync(Started(GameMode.Standard) with { Date = _date.AddDays(1), Seed = DailySeed.For(_date.AddDays(1), GameMode.Standard) })).Should().BeTrue();

        DailyRepository afterRestart = await RepositoryAsync();
        (await afterRestart.TryBeginAsync(Started(GameMode.Standard))).Should().BeFalse("the database still has the attempt");
        using SqliteConnection connection = _file.Open();
        Sql.Rows(connection, "SELECT COUNT(*) AS Count FROM DailyResults").Should().Equal("Count=3");
    }

    [Fact]
    public async Task EveryField_RoundTrips()
    {
        DailyRepository sut = await RepositoryAsync();
        await sut.TryBeginAsync(Started(GameMode.SuperBoard));
        DailyResult finished = Started(GameMode.SuperBoard) with
        {
            Outcome = DailyOutcome.Completed,
            Score = 87,
            WordsFound = 23,
            TotalWords = 140,
            LongestWord = "TRAINERS",
            FinishedAtUtc = _started.AddMinutes(4).AddTicks(1234567),
        };

        await sut.FinishAsync(finished);

        (await sut.GetDayAsync(_date)).Should().ContainSingle().Which.Should().Be(finished);
    }

    [Fact]
    public async Task TheScoreSoFar_IsSaved_OnlyWhileTheAttemptIsBeingPlayed()
    {
        DailyRepository sut = await RepositoryAsync();
        await sut.TryBeginAsync(Started(GameMode.Standard));

        (await sut.SaveProgressAsync(Progress(GameMode.Standard, 5))).Should().BeTrue();
        (await sut.GetDayAsync(_date)).Single().Should().Match<DailyResult>(r => r.Outcome == DailyOutcome.Started && r.Score == 5);

        await sut.FinishAsync(Progress(GameMode.Standard, 9) with { Outcome = DailyOutcome.Quit, FinishedAtUtc = _started.AddMinutes(1) });

        (await sut.SaveProgressAsync(Progress(GameMode.Standard, 50))).Should().BeFalse("a finished attempt never changes");
        (await sut.SaveProgressAsync(Progress(GameMode.BigBoard, 50))).Should().BeFalse("there is no attempt to save");
        (await sut.GetDayAsync(_date)).Single().Score.Should().Be(9);
    }

    [Fact]
    public async Task ACompletedDaily_MovesTheStreak_AndAQuitOneDoesNot()
    {
        DailyRepository sut = await RepositoryAsync();
        await sut.TryBeginAsync(Started(GameMode.Standard));
        await sut.TryBeginAsync(Started(GameMode.BigBoard));

        DailyFinish quit = await sut.FinishAsync(Progress(GameMode.Standard, 4) with { Outcome = DailyOutcome.Quit, FinishedAtUtc = _started });
        quit.Recorded.Should().BeTrue();
        quit.Streak.Should().Be(DailyStreak.None);

        DailyFinish completed = await sut.FinishAsync(Progress(GameMode.BigBoard, 12) with { Outcome = DailyOutcome.Completed, FinishedAtUtc = _started });
        completed.Should().Be(new DailyFinish(true, new DailyStreak(1, 1, _date)));
        (await (await RepositoryAsync()).GetStreakAsync()).Should().Be(new DailyStreak(1, 1, _date), "the streak is stored");
    }

    [Fact]
    public async Task AFinishedAttempt_IsNeverFinishedAgain_AndNeverMovesTheStreakTwice()
    {
        DailyRepository sut = await RepositoryAsync();
        await sut.TryBeginAsync(Started(GameMode.Standard));
        await sut.FinishAsync(Progress(GameMode.Standard, 12) with { Outcome = DailyOutcome.Completed, FinishedAtUtc = _started });

        DailyFinish again = await sut.FinishAsync(Progress(GameMode.Standard, 99) with { Outcome = DailyOutcome.Completed, FinishedAtUtc = _started });
        DailyFinish unknown = await sut.FinishAsync(Progress(GameMode.SuperBoard, 99) with { Outcome = DailyOutcome.Completed, FinishedAtUtc = _started });

        again.Should().Be(new DailyFinish(false, new DailyStreak(1, 1, _date)));
        unknown.Recorded.Should().BeFalse("a Daily that was never started can't be finished");
        (await sut.GetDayAsync(_date)).Single().Score.Should().Be(12);
    }

    [Fact]
    public async Task TheStreak_FollowsConsecutiveDays_AndIgnoresABackwardsClock()
    {
        DailyRepository sut = await RepositoryAsync();
        foreach (DateOnly day in new[] { _date.AddDays(-2), _date.AddDays(-1), _date, _date.AddDays(-9) })
        {
            DailyResult attempt = Started(GameMode.Standard) with { Date = day, Seed = DailySeed.For(day, GameMode.Standard) };
            await sut.TryBeginAsync(attempt);
            await sut.FinishAsync(attempt with { Outcome = DailyOutcome.Completed, FinishedAtUtc = _started });
        }

        (await sut.GetStreakAsync()).Should().Be(new DailyStreak(3, 3, _date), "the Daily of nine days ago, played last, changed nothing");
    }

    [Fact]
    public async Task ABoardsTopDailies_AreItsBestScores_NewestFirstOnATie()
    {
        DailyRepository sut = await RepositoryAsync();
        int[] scores = [30, 80, 30, 55];
        for (int i = 0; i < scores.Length; i++)
        {
            DateOnly day = _date.AddDays(-i);
            DailyResult attempt = Started(GameMode.BigBoard) with { Date = day, Seed = DailySeed.For(day, GameMode.BigBoard) };
            await sut.TryBeginAsync(attempt);
            await sut.FinishAsync(attempt with { Outcome = DailyOutcome.Completed, Score = scores[i], FinishedAtUtc = _started });
        }

        await sut.TryBeginAsync(Started(GameMode.Standard));

        IReadOnlyList<DailyResult> top = await sut.GetTopAsync(GameMode.BigBoard, 3);

        top.Select(r => (r.Date, r.Score)).Should().Equal((_date.AddDays(-1), 80), (_date.AddDays(-3), 55), (_date, 30));
    }

    [Fact]
    public async Task ADayIsListed_InBoardOrder()
    {
        DailyRepository sut = await RepositoryAsync();
        await sut.TryBeginAsync(Started(GameMode.SuperBoard));
        await sut.TryBeginAsync(Started(GameMode.Standard));

        (await sut.GetDayAsync(_date)).Select(r => r.Board).Should().Equal(GameMode.Standard, GameMode.SuperBoard);
        (await sut.GetDayAsync(_date.AddDays(1))).Should().BeEmpty();
    }

    [Fact]
    public async Task ADamagedStreakRow_IsReadAsTheNearestConsistentStreak()
    {
        DailyRepository sut = await RepositoryAsync();
        _file.Execute("INSERT INTO DailyStreak (Id, CurrentStreak, BestStreak, LastCompletedDate) VALUES (1, 9, 4, '2026-10-20')");

        (await sut.GetStreakAsync()).Should().Be(new DailyStreak(9, 9, _date));

        _file.Execute("UPDATE DailyStreak SET CurrentStreak = 5, BestStreak = 7, LastCompletedDate = 'not a date'");
        (await sut.GetStreakAsync()).Should().Be(new DailyStreak(0, 7, null));
    }

    [Fact]
    public async Task AnUnreadableRecord_IsSkipped_NotFatal()
    {
        DailyRepository sut = await RepositoryAsync();
        await sut.TryBeginAsync(Started(GameMode.Standard));
        _file.Execute("INSERT INTO DailyResults (DailyDate, GameMode, Seed, Outcome, StartedAt) VALUES ('2026-10-20', 'HugeBoard', 'X', 'Started', '2026-10-20T18:00:00.0000000Z')");

        (await sut.GetDayAsync(_date)).Select(r => r.Board).Should().Equal(GameMode.Standard);
    }

    [Fact]
    public async Task FinishingWithAStartedOutcome_IsRefused()
    {
        DailyRepository sut = await RepositoryAsync();

        Func<Task> act = () => sut.FinishAsync(Started(GameMode.Standard));

        await act.Should().ThrowAsync<ArgumentException>();
    }

    private static DailyResult Started(GameMode board) => DailyResult.Started(GameSetup.Daily(board, _date), _started);

    private static DailyResult Progress(GameMode board, int score) =>
        Started(board) with { Score = score, WordsFound = score, TotalWords = 60, LongestWord = "STAIN" };

    private async Task<DailyRepository> RepositoryAsync()
    {
        BafflewordDatabase database = _file.CreateDatabase();
        _databases.Add(database);
        await database.InitializeAsync();
        return new DailyRepository(database, NullLogger<DailyRepository>.Instance);
    }
}
