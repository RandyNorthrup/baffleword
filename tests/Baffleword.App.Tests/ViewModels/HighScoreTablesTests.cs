// <copyright file="HighScoreTablesTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Navigation;
using Baffleword.App.ViewModels;
using Baffleword.Core.Daily;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// The High Scores screen's three tables per board: Tournament (fresh boards), Seeded (each score with its board code)
/// and Daily (the best attempts, each with its date). A Daily statistics tab joins the Statistics screen.
/// </summary>
public sealed class HighScoreTablesTests
{
    private readonly Mock<IHighScoreService> _highScores = new();
    private readonly Mock<INavigationService> _navigation = new();

    public HighScoreTablesTests()
    {
        _highScores.Setup(s => s.GetTopScoresAsync(It.IsAny<HighScoreTable>(), It.IsAny<int>())).ReturnsAsync([]);
    }

    [Fact]
    public async Task TheSeededTable_ListsEachScoreWithItsBoardCode_AndNeverReadsThePlainTable()
    {
        var seed = new BoardSeed(0x0123456789ABCDEFUL);
        _highScores.Setup(s => s.GetTopScoresAsync(HighScoreTable.Seeded(GameMode.BigBoard), It.IsAny<int>())).ReturnsAsync(
        [
            new HighScoreEntry { Score = 140, WordsFound = 30, LongestWord = "STRAINER", CompletionPercentage = 41.26, GameMode = GameMode.BigBoard, Seed = seed.Code, AchievedAt = new DateTime(2026, 10, 19, 12, 0, 0, DateTimeKind.Utc) },
        ]);
        var sut = new HighScoresViewModel(_highScores.Object, StubDaily.Create(), _navigation.Object, NullLogger<HighScoresViewModel>.Instance);
        await sut.LoadTask;

        sut.ShowBigBoardCommand.Execute(null);
        await sut.LoadTask;
        sut.ShowSeededCommand.Execute(null);
        await sut.LoadTask;

        sut.IsSeededSelected.Should().BeTrue();
        sut.DetailHeader.Should().Be("Board Code");
        sut.Scores.Should().ContainSingle().Which.Should().Match<HighScoreRowViewModel>(row =>
            row.Score == 140 && row.Detail == new BoardCode(GameMode.BigBoard, seed).Text && row.CompletionText == "41.3%");
        _highScores.Verify(s => s.GetTopScoresAsync(HighScoreTable.Seeded(GameMode.BigBoard), It.IsAny<int>()), Times.Once);
    }

    [Fact]
    public async Task TheDailyTable_ListsTheBestAttempts_WithTheirDailyDates()
    {
        var day = new DateOnly(2026, 10, 18);
        Mock<IDailyService> daily = StubDaily.Mock(new DateOnly(2026, 10, 20));
        daily.Setup(d => d.GetTopAsync(GameMode.Standard, It.IsAny<int>())).ReturnsAsync(
        [
            new DailyResult(day, GameMode.Standard, DailySeed.For(day, GameMode.Standard), DailyOutcome.Completed, 47, 18, 52, "STRAIN", DateTime.UtcNow, DateTime.UtcNow),
        ]);
        var sut = new HighScoresViewModel(_highScores.Object, daily.Object, _navigation.Object, NullLogger<HighScoresViewModel>.Instance);

        sut.ShowDailyCommand.Execute(null);
        await sut.LoadTask;

        sut.IsDailySelected.Should().BeTrue();
        sut.DateHeader.Should().Be("Daily");
        sut.Scores.Should().ContainSingle().Which.Should().Be(new HighScoreRowViewModel(1, 47, 18, "STRAIN", "34.6%", "Oct 18, 2026"));
        _highScores.Verify(s => s.GetTopScoresAsync(It.Is<HighScoreTable>(t => t.PlayStyleKey == "Daily"), It.IsAny<int>()), Times.Never, "the Daily records are not a high-score table");
    }

    [Fact]
    public async Task AnEmptyTable_SaysWhereToPlay()
    {
        var sut = new HighScoresViewModel(_highScores.Object, StubDaily.Create(), _navigation.Object, NullLogger<HighScoresViewModel>.Instance);

        sut.ShowDailyCommand.Execute(null);
        await sut.LoadTask;

        sut.IsEmpty.Should().BeTrue();
        sut.EmptyText.Should().Contain("Play hub");
    }

    [Fact]
    public async Task ATableThatFailsToLoad_IsShownEmpty_NeverWithTheLastTablesRows()
    {
        _highScores.Setup(s => s.GetTopScoresAsync(HighScoreTable.Tournament(GameMode.Standard), It.IsAny<int>())).ReturnsAsync(
        [
            new HighScoreEntry { Score = 90, WordsFound = 20, LongestWord = "STRAIN", GameMode = GameMode.Standard, AchievedAt = new DateTime(2026, 10, 19, 12, 0, 0, DateTimeKind.Utc) },
        ]);
        _highScores.Setup(s => s.GetTopScoresAsync(HighScoreTable.Seeded(GameMode.Standard), It.IsAny<int>())).ThrowsAsync(new InvalidOperationException("disk error"));
        var sut = new HighScoresViewModel(_highScores.Object, StubDaily.Create(), _navigation.Object, NullLogger<HighScoresViewModel>.Instance);
        await sut.LoadTask;
        sut.Scores.Should().ContainSingle();

        sut.ShowSeededCommand.Execute(null);
        await sut.LoadTask;

        sut.Scores.Should().BeEmpty("the Tournament rows must not show under the Seeded headings");
        sut.IsEmpty.Should().BeTrue();
    }

    [Fact]
    public async Task TheStatisticsDailyTab_ReadsTheDailyScope()
    {
        var statistics = new Mock<IStatisticsService>();
        statistics.Setup(s => s.GetStatisticsAsync()).ReturnsAsync(new GameStatistics());
        statistics.Setup(s => s.GetStatisticsAsync(PlayStyle.Daily, null)).ReturnsAsync(new GameStatistics { TotalRoundsPlayed = 6, HighestRoundScore = 88 });
        var sut = new StatisticsViewModel(statistics.Object, _navigation.Object, NullLogger<StatisticsViewModel>.Instance);
        await sut.LoadTask;

        sut.Styles.Single(t => t.Label == "Daily").SelectCommand.Execute(null);
        await sut.LoadTask;

        sut.Style.Should().Be(PlayStyle.Daily);
        sut.RoundsPlayedText.Should().Be("6");
        sut.HighestRoundScoreText.Should().Be("88");
        sut.ScopeText.Should().Be("Daily rounds on every board");
        sut.ScopeNote.Should().Contain("Dailies played to the end of the timer");
    }
}
