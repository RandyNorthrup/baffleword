// <copyright file="MathHistoryTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Data.Tests;

using AwesomeAssertions;
using Baffleword.Core.Numeracy;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Baffleword.Data.Models;
using Baffleword.Data.Repositories;
using Baffleword.Data.Tests.Support;
using Moq;
using Xunit;

public sealed class MathHistoryTests
{
    [Fact]
    public async Task RankedScoresAreScopedByPuzzleAndSizeAndARepeatedFinishCountsOnce()
    {
        using var profile = new TempDatabase();
        using BafflewordDatabase database = profile.CreateDatabase();
        await database.InitializeAsync();
        var history = new MathHistory(database);
        var factory = new MathBoardFactory(Mock.Of<IBoardGenerator>(), Mock.Of<IBoardSolver>(), new ScoringService());
        var day = new DateOnly(2026, 11, 26);
        var code = new MathBoardCode(MathPuzzleMode.SumHunt, 4, MathDifficulty.Medium, MathPractice.None, new BoardSeed(42));
        MathRound round = factory.Create(code.Mode, code.Size, code.Difficulty, code.Seed);
        round.Submit([round.Board[0, 1], round.Board[0, 2]]);
        round.Score.Should().BePositive();
        Guid id = Guid.NewGuid();
        await history.FinishAsync(id, code, "Tournament", round, day);
        await history.FinishAsync(id, code, "Tournament", round, day);
        await history.FinishAsync(Guid.NewGuid(), code, "Replay", round, day);
        MathRecordBook book = await history.StandingsAsync(code.Mode, code.Size);
        book.Rounds.Should().Be(2);
        book.Leaders.Should().ContainSingle();
        book.Leaders[0].Score.Should().Be(round.Score);
        book.Leaders[0].Day.Should().Be(day);
        (await history.StandingsAsync(code.Mode, 6)).Rounds.Should().Be(0);
        (await history.StandingsAsync(MathPuzzleMode.EquationPath, 4)).Rounds.Should().Be(0);
    }

    [Fact]
    public async Task TwoStartsOnTheSameDateClaimOnlyOneRankedAttempt()
    {
        using var profile = new TempDatabase();
        using BafflewordDatabase database = profile.CreateDatabase();
        await database.InitializeAsync();
        var history = new MathHistory(database);
        var day = new DateOnly(2026, 11, 26);
        var code = new MathBoardCode(MathPuzzleMode.MakeTheTarget, 4, MathDifficulty.Medium, MathPractice.None, new BoardSeed(12));
        bool[] results = await Task.WhenAll(
            Task.Run(() => history.ReserveDailyAsync(Guid.NewGuid(), day, code), TestContext.Current.CancellationToken),
            Task.Run(() => history.ReserveDailyAsync(Guid.NewGuid(), day, code), TestContext.Current.CancellationToken));
        results.Count(value => value).Should().Be(1);
        (await history.DailyPlayedAsync(day)).Should().BeTrue();
        (await history.DailyPlayedAsync(day.AddDays(1))).Should().BeFalse();
    }
}
