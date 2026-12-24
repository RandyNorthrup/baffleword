// <copyright file="HighScoresViewModelTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using System.Windows.Input;
using AwesomeAssertions;
using Baffleword.App.Navigation;
using Baffleword.App.ViewModels;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

public sealed class HighScoresViewModelTests
{
    private readonly Mock<IHighScoreService> _highScoreService = new();
    private readonly Mock<INavigationService> _navigation = new();

    public HighScoresViewModelTests()
    {
        _highScoreService.Setup(s => s.GetTopScoresAsync(It.IsAny<HighScoreTable>(), It.IsAny<int>()))
            .ReturnsAsync(new List<HighScoreEntry>());
    }

    [Fact]
    public void BackCommand_NavigatesToMainMenu()
    {
        var sut = new HighScoresViewModel(_highScoreService.Object, StubDaily.Create(), _navigation.Object, NullLogger<HighScoresViewModel>.Instance);

        sut.BackCommand.Execute(null);

        _navigation.Verify(n => n.NavigateTo<MainMenuViewModel>(), Times.Once);
    }

    [Fact]
    public void Scores_InitiallyEmpty()
    {
        var sut = new HighScoresViewModel(_highScoreService.Object, StubDaily.Create(), _navigation.Object, NullLogger<HighScoresViewModel>.Instance);

        sut.Scores.Should().BeEmpty();
    }

    [Fact]
    public async Task LoadScores_PopulatesScoresCollection()
    {
        var entries = new List<HighScoreEntry>
        {
            new() { Score = 100, WordsFound = 10, LongestWord = "test", AchievedAt = DateTime.Now },
            new() { Score = 80, WordsFound = 8, LongestWord = "word", AchievedAt = DateTime.Now },
        };

        _highScoreService.Setup(s => s.GetTopScoresAsync(It.IsAny<HighScoreTable>(), It.IsAny<int>()))
            .ReturnsAsync(entries);

        var sut = new HighScoresViewModel(_highScoreService.Object, StubDaily.Create(), _navigation.Object, NullLogger<HighScoresViewModel>.Instance);

        // Allow the async load to complete
        await Task.Delay(100, TestContext.Current.CancellationToken);

        sut.Scores.Should().HaveCount(2);
    }

    // Every row carries its place in the table, #1 first.
    [Fact]
    public async Task EveryRow_CarriesItsRank()
    {
        var entries = new List<HighScoreEntry>
        {
            new() { Score = 100, WordsFound = 10, LongestWord = "test", AchievedAt = DateTime.Now },
            new() { Score = 80, WordsFound = 8, LongestWord = "word", AchievedAt = DateTime.Now },
            new() { Score = 60, WordsFound = 6, LongestWord = "tide", AchievedAt = DateTime.Now },
        };
        _highScoreService.Setup(s => s.GetTopScoresAsync(It.IsAny<HighScoreTable>(), It.IsAny<int>())).ReturnsAsync(entries);

        var sut = new HighScoresViewModel(_highScoreService.Object, StubDaily.Create(), _navigation.Object, NullLogger<HighScoresViewModel>.Instance);
        await sut.LoadTask;

        sut.Scores.Select(row => row.RankText).Should().Equal("#1", "#2", "#3");
    }

    [Fact]
    public void SelectedMode_DefaultsToStandard()
    {
        var sut = new HighScoresViewModel(_highScoreService.Object, StubDaily.Create(), _navigation.Object, NullLogger<HighScoresViewModel>.Instance);

        sut.SelectedMode.Should().Be(GameMode.Standard);
        sut.IsStandardSelected.Should().BeTrue();
        sut.IsBigBoardSelected.Should().BeFalse();
        sut.IsSuperBoardSelected.Should().BeFalse();
    }

    [Fact]
    public void ShowBigBoardCommand_ChangesSelectedMode()
    {
        var sut = new HighScoresViewModel(_highScoreService.Object, StubDaily.Create(), _navigation.Object, NullLogger<HighScoresViewModel>.Instance);

        sut.ShowBigBoardCommand.Execute(null);

        sut.SelectedMode.Should().Be(GameMode.BigBoard);
        sut.IsBigBoardSelected.Should().BeTrue();
    }

    [Theory]
    [InlineData(GameMode.Standard)]
    [InlineData(GameMode.BigBoard)]
    [InlineData(GameMode.SuperBoard)]
    public async Task EachBoardTab_ShowsThatBoardsTournamentTable(GameMode board)
    {
        var sut = new HighScoresViewModel(_highScoreService.Object, StubDaily.Create(), _navigation.Object, NullLogger<HighScoresViewModel>.Instance);
        _highScoreService.Setup(s => s.GetTopScoresAsync(HighScoreTable.Tournament(board), 50))
            .ReturnsAsync([new HighScoreEntry { Score = 321, GameMode = board }]);

        ICommand select = board switch
        {
            GameMode.BigBoard => sut.ShowBigBoardCommand,
            GameMode.SuperBoard => sut.ShowSuperBoardCommand,
            _ => sut.ShowStandardCommand,
        };
        select.Execute(null);
        await Task.Delay(100, TestContext.Current.CancellationToken);

        _highScoreService.Verify(s => s.GetTopScoresAsync(HighScoreTable.Tournament(board), 50), Times.AtLeastOnce);
        sut.Scores.Should().ContainSingle().Which.Score.Should().Be(321);
    }

    [Fact]
    public async Task TheVariantTabs_ShowTheNumbersAndCipherTables_RankedApartFromPlainLetters()
    {
        _highScoreService.Setup(s => s.GetTopScoresAsync(HighScoreTable.Tournament(GameMode.BigBoard), 50))
            .ReturnsAsync([new HighScoreEntry { Score = 100, GameMode = GameMode.BigBoard }]);
        _highScoreService.Setup(s => s.GetTopScoresAsync(HighScoreTable.Tournament(GameMode.BigBoard, GameVariants.Cipher), 50))
            .ReturnsAsync([new HighScoreEntry { Score = 77, GameMode = GameMode.BigBoard }]);
        var sut = new HighScoresViewModel(_highScoreService.Object, StubDaily.Create(), _navigation.Object, NullLogger<HighScoresViewModel>.Instance);
        await sut.LoadTask;

        sut.IsPlainSelected.Should().BeTrue();
        sut.ShowsVariantTabs.Should().BeTrue();
        sut.ShowBigBoardCommand.Execute(null);
        await sut.LoadTask;
        sut.Scores.Should().ContainSingle().Which.Score.Should().Be(100);

        sut.ShowCipherCommand.Execute(null);
        await sut.LoadTask;

        sut.SelectedVariant.Should().Be(GameVariants.Cipher);
        sut.IsCipherSelected.Should().BeTrue();
        sut.Scores.Should().ContainSingle().Which.Score.Should().Be(77);
        sut.TableNote.Should().Be("Cipher rounds on a fresh board: official timers and word lengths, ranked apart.");

        sut.ShowNumbersCommand.Execute(null);
        await sut.LoadTask;

        sut.Scores.Should().BeEmpty();
        sut.EmptyText.Should().Be("No Numbers scores yet. Play Numbers from the Play hub's Variants row.");
        _highScoreService.Verify(s => s.GetTopScoresAsync(HighScoreTable.Tournament(GameMode.BigBoard, GameVariants.Numbers), 50), Times.Once);

        sut.ShowDailyCommand.Execute(null);
        await sut.LoadTask;

        sut.ShowsVariantTabs.Should().BeFalse("the Daily is always plain");
    }

    [Fact]
    public async Task AVariantsSeededTable_ShowsCodesThatKeepTheVariant()
    {
        var seed = new BoardSeed(0xBEEFUL);
        _highScoreService.Setup(s => s.GetTopScoresAsync(HighScoreTable.Seeded(GameMode.Standard, GameVariants.Numbers), 50))
            .ReturnsAsync([new HighScoreEntry { Score = 55, GameMode = GameMode.Standard, Seed = seed.Code }]);
        var sut = new HighScoresViewModel(_highScoreService.Object, StubDaily.Create(), _navigation.Object, NullLogger<HighScoresViewModel>.Instance);
        await sut.LoadTask;

        sut.ShowSeededCommand.Execute(null);
        sut.ShowNumbersCommand.Execute(null);
        await sut.LoadTask;

        HighScoreRowViewModel row = sut.Scores.Should().ContainSingle().Subject;
        BoardCode.TryParse(row.Detail, out BoardCode code).Should().BeTrue();
        code.Should().Be(new BoardCode(GameMode.Standard, seed, GameVariants.Numbers), "the code shown replays the Numbers round");
        sut.TableNote.Should().Be("Numbers rounds played from a board code, ranked apart from fresh boards.");
    }

    [Fact]
    public void Constructor_ThrowsOnNullHighScoreService()
    {
        FluentActions.Invoking(() => new HighScoresViewModel(null!, StubDaily.Create(), _navigation.Object, NullLogger<HighScoresViewModel>.Instance))
            .Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Constructor_ThrowsOnNullNavigation()
    {
        FluentActions.Invoking(() => new HighScoresViewModel(_highScoreService.Object, StubDaily.Create(), null!, NullLogger<HighScoresViewModel>.Instance))
            .Should().Throw<ArgumentNullException>();
    }
}
