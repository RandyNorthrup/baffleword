// <copyright file="StatisticsViewModelTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Navigation;
using Baffleword.App.ViewModels;
using Baffleword.Core.Models;
using Baffleword.Core.Services;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

public sealed class StatisticsViewModelTests
{
    private static readonly string[] _displayPropertyNames =
    [
        nameof(StatisticsViewModel.IsLoading),
        nameof(StatisticsViewModel.HasPlayed),
        nameof(StatisticsViewModel.ShowEmptyState),
        nameof(StatisticsViewModel.RoundsPlayedText),
        nameof(StatisticsViewModel.TotalScoreText),
        nameof(StatisticsViewModel.AverageScoreText),
        nameof(StatisticsViewModel.HighestRoundScoreText),
        nameof(StatisticsViewModel.TotalWordsFoundText),
        nameof(StatisticsViewModel.AverageWordsText),
        nameof(StatisticsViewModel.LongestWordText),
        nameof(StatisticsViewModel.BestCompletionText),
        nameof(StatisticsViewModel.TotalPlayTimeText),
    ];

    private readonly Mock<IStatisticsService> _statisticsService = new();
    private readonly Mock<INavigationService> _navigation = new();

    [Fact]
    public async Task LoadTask_WithKnownStatistics_FormatsEveryDisplayProperty()
    {
        // 7 rounds, 1000 points, 250 words, 1h 5m 9s of play.
        GameStatistics stats = new()
        {
            TotalRoundsPlayed = 7,
            TotalScore = 1000,
            HighestRoundScore = 312,
            TotalWordsFound = 250,
            LongestWordEver = "QUIZZICAL",
            BestCompletionPercentage = 37.46,
            TotalPlayTime = TimeSpan.FromSeconds(3909),
        };
        _statisticsService.Setup(s => s.GetStatisticsAsync()).ReturnsAsync(stats);

        StatisticsViewModel sut = CreateSut();
        await sut.LoadTask;

        sut.IsLoading.Should().BeFalse();
        sut.HasPlayed.Should().BeTrue();
        sut.ShowEmptyState.Should().BeFalse();
        sut.RoundsPlayedText.Should().Be("7");
        sut.TotalScoreText.Should().Be("1,000");

        // 1000 / 7 = 142.857... -> one decimal place.
        sut.AverageScoreText.Should().Be("142.9");
        sut.HighestRoundScoreText.Should().Be("312");
        sut.TotalWordsFoundText.Should().Be("250");

        // 250 / 7 = 35.714... -> one decimal place.
        sut.AverageWordsText.Should().Be("35.7");
        sut.LongestWordText.Should().Be("QUIZZICAL");
        sut.BestCompletionText.Should().Be("37.5%");
        sut.TotalPlayTimeText.Should().Be("1h 05m 09s");
    }

    [Fact]
    public async Task LoadTask_WithZeroRounds_ShowsZeroAveragesDashAndEmptyState()
    {
        _statisticsService.Setup(s => s.GetStatisticsAsync()).ReturnsAsync(new GameStatistics());

        StatisticsViewModel sut = CreateSut();
        await sut.LoadTask;

        sut.HasPlayed.Should().BeFalse();
        sut.ShowEmptyState.Should().BeTrue();
        sut.RoundsPlayedText.Should().Be("0");
        sut.TotalScoreText.Should().Be("0");
        sut.AverageScoreText.Should().Be("0.0");
        sut.AverageWordsText.Should().Be("0.0");
        sut.HighestRoundScoreText.Should().Be("0");
        sut.TotalWordsFoundText.Should().Be("0");
        sut.LongestWordText.Should().Be("—");
        sut.BestCompletionText.Should().Be("0.0%");
        sut.TotalPlayTimeText.Should().Be("0m 00s");
    }

    [Theory]
    [InlineData(309, "5m 09s")]
    [InlineData(59, "0m 59s")]
    [InlineData(3600, "1h 00m 00s")]
    [InlineData(3909, "1h 05m 09s")]
    [InlineData(90061, "25h 01m 01s")]
    public async Task TotalPlayTimeText_FormatsHoursMinutesAndSeconds(int totalSeconds, string expected)
    {
        _statisticsService.Setup(s => s.GetStatisticsAsync()).ReturnsAsync(new GameStatistics
        {
            TotalRoundsPlayed = 1,
            TotalPlayTime = TimeSpan.FromSeconds(totalSeconds),
        });

        StatisticsViewModel sut = CreateSut();
        await sut.LoadTask;

        sut.TotalPlayTimeText.Should().Be(expected);
    }

    [Fact]
    public async Task LoadTask_WhenStatisticsArriveLater_RaisesPropertyChangedForDisplayProperties()
    {
        TaskCompletionSource<GameStatistics> pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _statisticsService.Setup(s => s.GetStatisticsAsync()).Returns(pending.Task);

        StatisticsViewModel sut = CreateSut();
        List<string?> changed = [];
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        sut.IsLoading.Should().BeTrue();
        sut.ShowEmptyState.Should().BeFalse("the empty state must not flash while statistics are loading");
        sut.HasPlayed.Should().BeFalse();

        pending.SetResult(new GameStatistics { TotalRoundsPlayed = 2, TotalScore = 30, LongestWordEver = "PLANET" });
        await sut.LoadTask;

        sut.IsLoading.Should().BeFalse();
        sut.HasPlayed.Should().BeTrue();
        sut.AverageScoreText.Should().Be("15.0");
        sut.LongestWordText.Should().Be("PLANET");
        changed.Should().Contain(_displayPropertyNames);
    }

    [Fact]
    public async Task LoadTask_WhenServiceThrows_SaysTheStatsCouldNotBeLoaded_InsteadOfTheEmptyState()
    {
        // A load failure isn't "no rounds played yet".
        _statisticsService.Setup(s => s.GetStatisticsAsync()).ThrowsAsync(new InvalidOperationException("database unavailable"));

        StatisticsViewModel sut = CreateSut();
        Func<Task> awaitLoad = async () => await sut.LoadTask;

        await awaitLoad.Should().NotThrowAsync();
        sut.IsLoading.Should().BeFalse();
        sut.HasPlayed.Should().BeFalse();
        sut.LoadFailed.Should().BeTrue();
        StatisticsViewModel.LoadFailedText.Should().Be("Your stats couldn't be loaded. Try again later; nothing was lost.");
        sut.ShowEmptyState.Should().BeFalse("the empty state would say no round was ever played");
        sut.LongestWordText.Should().Be("—");
    }

    [Fact]
    public async Task ALaterLoad_ThatWorks_ClearsTheFailure()
    {
        _statisticsService.SetupSequence(s => s.GetStatisticsAsync())
            .ThrowsAsync(new InvalidOperationException("database unavailable"))
            .ReturnsAsync(new GameStatistics { TotalRoundsPlayed = 2 });
        StatisticsViewModel sut = CreateSut();
        await sut.LoadTask;

        sut.Styles[0].SelectCommand.Execute(null);
        await sut.LoadTask;

        sut.LoadFailed.Should().BeFalse();
        sut.HasPlayed.Should().BeTrue();
    }

    [Fact]
    public void BackCommand_NavigatesToMainMenu()
    {
        _statisticsService.Setup(s => s.GetStatisticsAsync()).ReturnsAsync(new GameStatistics());
        StatisticsViewModel sut = CreateSut();

        sut.BackCommand.Execute(null);

        _navigation.Verify(n => n.NavigateTo<MainMenuViewModel>(), Times.Once);
    }

    [Fact]
    public void Constructor_WithNullStatisticsService_ThrowsArgumentNullException()
    {
        Action act = () => new StatisticsViewModel(null!, _navigation.Object, NullLogger<StatisticsViewModel>.Instance);

        act.Should().Throw<ArgumentNullException>().WithParameterName("statisticsService");
    }

    [Fact]
    public void Constructor_WithNullNavigation_ThrowsArgumentNullException()
    {
        Action act = () => new StatisticsViewModel(_statisticsService.Object, null!, NullLogger<StatisticsViewModel>.Instance);

        act.Should().Throw<ArgumentNullException>().WithParameterName("navigation");
    }

    [Fact]
    public void Constructor_WithNullLogger_ThrowsArgumentNullException()
    {
        Action act = () => new StatisticsViewModel(_statisticsService.Object, _navigation.Object, null!);

        act.Should().Throw<ArgumentNullException>().WithParameterName("logger");
    }

    [Fact]
    public async Task Tabs_ShowEveryStyleFirst_ThenOneStyleOrOneBoard()
    {
        // Statistics are kept per setup: the tabs read one style and/or one board.
        _statisticsService.Setup(s => s.GetStatisticsAsync()).ReturnsAsync(new GameStatistics { TotalRoundsPlayed = 9, HighestRoundScore = 60 });
        _statisticsService.Setup(s => s.GetStatisticsAsync(PlayStyle.Casual, null)).ReturnsAsync(new GameStatistics { TotalRoundsPlayed = 4, HighestRoundScore = 400 });
        _statisticsService.Setup(s => s.GetStatisticsAsync(PlayStyle.Casual, GameMode.BigBoard)).ReturnsAsync(new GameStatistics { TotalRoundsPlayed = 1 });
        StatisticsViewModel sut = CreateSut();
        await sut.LoadTask;

        sut.Styles.Select(t => t.Label).Should().Equal("All Styles", "Tournament", "Casual", "Custom", "Daily");
        sut.Boards.Select(t => t.Label).Should().Equal("All Boards", "Standard", "Big Board", "Super Board");
        sut.Styles[0].IsSelected.Should().BeTrue();
        sut.RoundsPlayedText.Should().Be("9");
        sut.HighestRoundScoreLabel.Should().Be("Highest Ranked Score", "every style together counts only ranked rounds for the best score");
        sut.ScopeText.Should().Be("Every play style on every board");

        sut.Styles[2].SelectCommand.Execute(null);
        await sut.LoadTask;

        sut.Style.Should().Be(PlayStyle.Casual);
        sut.Styles.Single(t => t.IsSelected).Label.Should().Be("Casual");
        sut.RoundsPlayedText.Should().Be("4");
        sut.HighestRoundScoreText.Should().Be("400");
        sut.HighestRoundScoreLabel.Should().Be("Highest Round Score");
        sut.ScopeText.Should().Be("Casual rounds on every board");

        sut.Boards[2].SelectCommand.Execute(null);
        await sut.LoadTask;

        sut.RoundsPlayedText.Should().Be("1");
        sut.ScopeText.Should().Be("Casual rounds on the Big Board");
        _statisticsService.Verify(s => s.GetStatisticsAsync(PlayStyle.Casual, GameMode.BigBoard), Times.Once);
    }

    [Fact]
    public async Task TournamentOnOneBoard_NotesThatOlderRoundsCountUnderAllBoards()
    {
        _statisticsService.Setup(s => s.GetStatisticsAsync()).ReturnsAsync(new GameStatistics());
        _statisticsService.Setup(s => s.GetStatisticsAsync(It.IsAny<PlayStyle?>(), It.IsAny<GameMode?>())).ReturnsAsync(new GameStatistics());
        StatisticsViewModel sut = CreateSut();
        await sut.LoadTask;

        sut.Styles[1].SelectCommand.Execute(null);
        sut.Boards[1].SelectCommand.Execute(null);
        await sut.LoadTask;

        sut.ScopeNote.Should().Contain("before boards were tracked");
        sut.EmptyStateText.Should().StartWith("No rounds yet here.");
    }

    [Fact]
    public async Task TheVariantTabs_ReadOneDisplayVariant_WithTheStyleAndBoardChosen()
    {
        _statisticsService.Setup(s => s.GetStatisticsAsync()).ReturnsAsync(new GameStatistics { TotalRoundsPlayed = 9 });
        _statisticsService.Setup(s => s.GetStatisticsAsync(PlayStyle.Tournament, null)).ReturnsAsync(new GameStatistics { TotalRoundsPlayed = 6 });
        _statisticsService.Setup(s => s.GetStatisticsAsync(PlayStyle.Tournament, null, GameVariants.Cipher)).ReturnsAsync(new GameStatistics { TotalRoundsPlayed = 2 });
        _statisticsService.Setup(s => s.GetStatisticsAsync(null, GameMode.SuperBoard, GameVariants.Numbers)).ReturnsAsync(new GameStatistics { TotalRoundsPlayed = 1 });
        _statisticsService.Setup(s => s.GetStatisticsAsync(null, GameMode.SuperBoard, GameVariants.None)).ReturnsAsync(new GameStatistics { TotalRoundsPlayed = 3 });
        StatisticsViewModel sut = CreateSut();
        await sut.LoadTask;

        sut.Variants.Select(t => t.Label).Should().Equal("All Variants", "Plain", "Numbers", "Cipher");
        sut.Variants[0].IsSelected.Should().BeTrue();
        sut.Variant.Should().BeNull();

        sut.Styles[1].SelectCommand.Execute(null);
        await sut.LoadTask;
        sut.RoundsPlayedText.Should().Be("6", "every variant together, until one is chosen");

        sut.Variants[3].SelectCommand.Execute(null);
        await sut.LoadTask;

        sut.Variant.Should().Be(GameVariants.Cipher);
        sut.Variants.Single(t => t.IsSelected).Label.Should().Be("Cipher");
        sut.RoundsPlayedText.Should().Be("2");
        sut.ScopeText.Should().Be("Tournament rounds on every board, in Cipher");

        sut.Styles[0].SelectCommand.Execute(null);
        sut.Boards[3].SelectCommand.Execute(null);
        sut.Variants[2].SelectCommand.Execute(null);
        await sut.LoadTask;

        sut.RoundsPlayedText.Should().Be("1");
        sut.ScopeText.Should().Be("Every play style on the Super Board, in Numbers");

        sut.Variants[1].SelectCommand.Execute(null);
        await sut.LoadTask;

        sut.RoundsPlayedText.Should().Be("3", "plain letters are a variant scope of their own");
        sut.ScopeText.Should().Be("Every play style on the Super Board, in plain letters");
    }

    private StatisticsViewModel CreateSut()
    {
        return new StatisticsViewModel(_statisticsService.Object, _navigation.Object, NullLogger<StatisticsViewModel>.Instance);
    }
}
