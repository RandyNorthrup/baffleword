// <copyright file="RoundResultsViewModelTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.Services.Online;
using Baffleword.App.ViewModels;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// The results of a classic round. Every round's results are the award card, its rosette labeled
/// "New High Score!" for a top-50 entry and "Well Played!" otherwise; only a big moment (first place in a ranked table,
/// a Daily streak grown to a milestone) opens the trophy stage, with the moment's heading.
/// </summary>
public sealed class RoundResultsViewModelTests
{
    private readonly Mock<INavigationService> _navigation = new();
    private readonly FakeGameSession _session = new();
    private readonly RoundResultsViewModel _sut;

    public RoundResultsViewModelTests()
    {
        _sut = new RoundResultsViewModel(_navigation.Object, _session, new FakeClipboard(), NullLogger<RoundResultsViewModel>.Instance);
    }

    [Fact]
    public void LoadResults_SetsScore()
    {
        GameRound round = CreateCompletedRound();

        _sut.LoadResults(round);

        _sut.Score.Should().Be(round.Score);
    }

    [Theory]
    [InlineData("tournament", "Ranked Tournament")]
    [InlineData("daily", "Ranked Daily")]
    [InlineData("Claim", "Claim match")]
    [InlineData("Race", "Race match")]
    [InlineData("Word Cup", "Word Cup")]
    public void OnlineResultsKeepTheirCompetitionAndReturnToItsLobby(string style, string name)
    {
        var ticket = new RankedTicket("round", style, 4, "000000000000002a", [], 0, 180000, string.Empty, string.Empty, string.Empty);
        var setup = GameSetup.Tournament(GameMode.Standard, new BoardSeed(42));
        _sut.LoadResults(new GameRound(CreateTestBoard(), setup), isNewHighScore: true, firstInTable: true, competition: ticket);
        _sut.SubtitleText.Should().Be(name + " · Standard");
        _sut.HasBoardCode.Should().BeFalse();
        _sut.Trophy.Should().BeNull();
        _sut.NewRoundText.Should().Be("Online Play");
        _sut.NewRoundCommand.Execute(null);
        _navigation.Verify(n => n.NavigateTo<OnlineLobbyViewModel>(), Times.Once);
    }

    [Fact]
    public void LoadResults_SetsWordsFound()
    {
        GameRound round = CreateCompletedRound();

        _sut.LoadResults(round);

        _sut.WordsFound.Should().Be(round.ValidWordCount);
    }

    [Fact]
    public void LoadResults_SetsCompletionPercentage()
    {
        GameRound round = CreateCompletedRound();
        round.TotalPossibleWords = 10;

        _sut.LoadResults(round);

        _sut.CompletionPercentage.Should().Be(round.CompletionPercentage);
    }

    [Fact]
    public void LoadResults_SetsLongestWord()
    {
        GameRound round = CreateCompletedRound();

        _sut.LoadResults(round);

        _sut.LongestWord.Should().Be("TESTING");
    }

    [Fact]
    public void LoadResults_PopulatesFoundWords()
    {
        GameRound round = CreateCompletedRound();

        _sut.LoadResults(round);

        _sut.FoundWords.Should().HaveCount(2);
    }

    [Fact]
    public void LoadResults_PopulatesMissedWords()
    {
        GameRound round = CreateCompletedRound();
        round.AllPossibleWords = new List<string> { "CAT", "TESTING", "HELLO", "WORLD" };

        _sut.LoadResults(round);

        _sut.MissedWords.Should().HaveCount(2);
        _sut.MissedWords.Should().Contain("HELLO");
        _sut.MissedWords.Should().Contain("WORLD");
    }

    [Fact]
    public void NewRoundCommand_NavigatesToGameViewModel()
    {
        _sut.NewRoundCommand.Execute(null);

        _navigation.Verify(n => n.NavigateTo<GameViewModel>(), Times.Once);
    }

    [Theory]
    [InlineData(GameMode.Standard)]
    [InlineData(GameMode.BigBoard)]
    [InlineData(GameMode.SuperBoard)]
    public void NewRoundCommand_ReplaysTheFinishedRoundsSetup(GameMode board)
    {
        // The session has since moved on to another setup; "New Round" must still replay the round just played.
        GameSetup played = GameSetup.Tournament(board);
        _session.CurrentSetup = GameSetup.ForRules(GameMode.Standard, TimeSpan.FromMinutes(1), 3);
        _sut.LoadResults(new GameRound(CreateTestBoard(), played));
        var order = new List<string>();
        _navigation.Setup(n => n.NavigateTo<GameViewModel>()).Callback(() => order.Add($"navigate with {_session.CurrentSetup.Board}"));

        _sut.NewRoundCommand.Execute(null);

        _session.Selected.Should().Equal([played], "New Round replays the finished round's setup");
        order.Should().Equal([$"navigate with {board}"], "the setup is selected before the game screen reads it");
    }

    [Fact]
    public void NewRoundCommand_ReplaysASeededSetupWithItsSeed()
    {
        GameSetup played = GameSetup.Tournament(GameMode.BigBoard, new BoardSeed(42UL));
        _sut.LoadResults(new GameRound(CreateTestBoard(), played));

        _sut.NewRoundCommand.Execute(null);

        _session.Selected.Should().ContainSingle().Which.BoardSeed.Should().Be(new BoardSeed(42UL));
    }

    [Fact]
    public void NewRoundCommand_ClickedTwice_StartsOneRound()
    {
        var pending = new TaskCompletionSource();
        var session = new Mock<IGameSession>();
        session.Setup(s => s.SelectAsync(It.IsAny<GameSetup>())).Returns(pending.Task);
        var sut = new RoundResultsViewModel(_navigation.Object, session.Object, new FakeClipboard(), NullLogger<RoundResultsViewModel>.Instance);
        sut.LoadResults(CreateCompletedRound());

        sut.NewRoundCommand.Execute(null);
        sut.NewRoundCommand.Execute(null);
        pending.SetResult();

        session.Verify(s => s.SelectAsync(It.IsAny<GameSetup>()), Times.Once);
        _navigation.Verify(n => n.NavigateTo<GameViewModel>(), Times.Once);
    }

    [Fact]
    public void MainMenuCommand_NavigatesToMainMenu()
    {
        _sut.MainMenuCommand.Execute(null);

        _navigation.Verify(n => n.NavigateTo<MainMenuViewModel>(), Times.Once);
    }

    [Fact]
    public void Constructor_WithNullNavigation_ThrowsArgumentNullException()
    {
        Action act = () => new RoundResultsViewModel(null!, _session, new FakeClipboard(), NullLogger<RoundResultsViewModel>.Instance);

        act.Should().Throw<ArgumentNullException>().WithParameterName("navigation");
    }

    [Fact]
    public void Constructor_WithNullSession_ThrowsArgumentNullException()
    {
        Action act = () => new RoundResultsViewModel(_navigation.Object, null!, new FakeClipboard(), NullLogger<RoundResultsViewModel>.Instance);

        act.Should().Throw<ArgumentNullException>().WithParameterName("session");
    }

    [Fact]
    public void LoadResults_WithNullRound_ThrowsArgumentNullException()
    {
        Action act = () => _sut.LoadResults(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void LoadResults_NoValidWords_LongestWordIsEmpty()
    {
        GameRound round = new(CreateTestBoard(), TimeSpan.FromMinutes(3), 3);
        round.AddWordResult(new WordResult("XY", WordStatus.TooShort, 0));

        _sut.LoadResults(round);

        _sut.LongestWord.Should().BeEmpty();
    }

    [Fact]
    public void ATop50Entry_LabelsTheRosette_AndStaysOnTheAwardCard()
    {
        _sut.LoadResults(CreateCompletedRound(), isNewHighScore: true, daily: null, firstInTable: false);

        _sut.RosetteLabel.Should().Be("New High Score!");
        _sut.IsTrophyStage.Should().BeFalse("entering the top 50 is not a big moment");
        _sut.TrophyHeading.Should().BeEmpty();
    }

    [Fact]
    public void ARoundWithoutARecord_LabelsTheRosetteWellPlayed()
    {
        _sut.LoadResults(CreateCompletedRound());

        _sut.RosetteLabel.Should().Be("Well Played!");
        _sut.IsTrophyStage.Should().BeFalse();
    }

    [Fact]
    public void FirstPlaceInItsTable_OpensTheTrophyStage()
    {
        _sut.LoadResults(CreateCompletedRound(), isNewHighScore: true, daily: null, firstInTable: true);

        (_sut.IsTrophyStage, _sut.TrophyHeading).Should().Be((true, "New Best Score!"));
        _sut.Trophy!.Kind.Should().Be(Baffleword.Core.Results.TrophyMomentKind.FirstPlace);
    }

    [Fact]
    public void AnUnrankedRound_NeverOpensTheTrophyStage()
    {
        _sut.LoadResults(new GameRound(CreateTestBoard(), GameSetup.Casual(GameMode.Standard)), isNewHighScore: true, daily: null, firstInTable: true);

        _sut.IsTrophyStage.Should().BeFalse("an unranked round sets no record");
    }

    [Theory]
    [InlineData(7, true, true)]
    [InlineData(30, true, true)]
    [InlineData(8, true, false)]
    [InlineData(7, false, false)]
    public void ADailyThatGrowsTheStreakToAMilestone_OpensTheTrophyStage(int streak, bool grew, bool trophy)
    {
        var date = new DateOnly(2026, 10, 20);
        var round = new GameRound(CreateTestBoard(), GameSetup.Daily(GameMode.Standard, date));
        Baffleword.Core.Daily.DailyResult result = Baffleword.Core.Daily.DailyResult.From(round, Baffleword.Core.Daily.DailyOutcome.Completed, new DateTime(2026, 10, 20, 18, 3, 0, DateTimeKind.Utc));
        var completion = new Baffleword.Core.Daily.DailyCompletion(result, new Baffleword.Core.Daily.DailyStreak(streak, streak, date), Recorded: true) { StreakGrew = grew };

        _sut.LoadResults(round, isNewHighScore: false, completion);

        _sut.IsTrophyStage.Should().Be(trophy);
        if (trophy)
        {
            _sut.TrophyHeading.Should().Be($"{streak}-Day Streak!");
        }
    }

    // A moment is said once. The streak trophy's ribbon names the streak, so the chip under it keeps only
    // the best; a Daily without the trophy shows the streak on the chip.
    [Theory]
    [InlineData(7, true, false)]
    [InlineData(8, true, true)]
    public void TheStreakChip_NamesTheStreak_OnlyWhenTheRibbonDoesNot(int streak, bool grew, bool chipNamesStreak)
    {
        var date = new DateOnly(2026, 10, 20);
        var round = new GameRound(CreateTestBoard(), GameSetup.Daily(GameMode.Standard, date));
        Baffleword.Core.Daily.DailyResult result = Baffleword.Core.Daily.DailyResult.From(round, Baffleword.Core.Daily.DailyOutcome.Completed, new DateTime(2026, 10, 20, 18, 3, 0, DateTimeKind.Utc));
        var completion = new Baffleword.Core.Daily.DailyCompletion(result, new Baffleword.Core.Daily.DailyStreak(streak, 12, date), Recorded: true) { StreakGrew = grew };

        _sut.LoadResults(round, isNewHighScore: false, completion);

        _sut.ShowsStreakText.Should().Be(chipNamesStreak);
        _sut.BestStreakText.Should().Be("Best 12", "the best streak stays on the chip either way");
    }

    [Fact]
    public void LoadResults_WithNewHighScore_SetsIsNewHighScore()
    {
        _sut.LoadResults(CreateCompletedRound(), isNewHighScore: true);

        _sut.IsNewHighScore.Should().BeTrue();
    }

    [Fact]
    public void LoadResults_WithoutNewHighScore_ClearsIsNewHighScore()
    {
        // A later non-qualifying round must hide the banner again.
        _sut.LoadResults(CreateCompletedRound(), isNewHighScore: true);

        _sut.LoadResults(CreateCompletedRound());

        _sut.IsNewHighScore.Should().BeFalse();
    }

    [Fact]
    public void LoadResults_SortsFoundWordsByLengthDescThenAlphabeticallyIgnoringCase()
    {
        GameRound round = new(CreateTestBoard(), TimeSpan.FromMinutes(3), 3);
        round.AddWordResult(new WordResult("CAT", WordStatus.Valid, 1));
        round.AddWordResult(new WordResult("TESTING", WordStatus.Valid, 5));
        round.AddWordResult(new WordResult("ZEBRA", WordStatus.Valid, 2));
        round.AddWordResult(new WordResult("XYZZY", WordStatus.NotInDictionary, 0));
        round.AddWordResult(new WordResult("apple", WordStatus.Valid, 2));
        round.AddWordResult(new WordResult("DOG", WordStatus.Valid, 1));
        round.AddWordResult(new WordResult("BOAT", WordStatus.Valid, 1));

        _sut.LoadResults(round);

        _sut.FoundWords.Select(w => w.Word).Should().Equal("TESTING", "apple", "ZEBRA", "BOAT", "CAT", "DOG");
    }

    [Fact]
    public void LoadResults_SortsMissedWordsLongestFirstThenAlphabeticallyAndCountsThem()
    {
        GameRound round = new(CreateTestBoard(), TimeSpan.FromMinutes(3), 3);
        round.AddWordResult(new WordResult("CAT", WordStatus.Valid, 1));
        round.AddWordResult(new WordResult("TESTING", WordStatus.Valid, 5));
        round.AddWordResult(new WordResult("ZEBRA", WordStatus.Valid, 2));
        round.AllPossibleWords = ["ACT", "CAT", "BALE", "ABLEST", "testing", "able", "ZEBRA", "ACE", "TABLE"];
        round.TotalPossibleWords = 9;

        _sut.LoadResults(round);

        _sut.MissedWords.Should().Equal("ABLEST", "TABLE", "able", "BALE", "ACE", "ACT");
        _sut.MissedCount.Should().Be(6);
        _sut.MissedWordsHeader.Should().Be("Words You Missed (6 of 9)");
    }

    [Fact]
    public void LoadResults_WithoutSolvedWords_HasNoMissedWords()
    {
        GameRound round = CreateCompletedRound();

        _sut.LoadResults(round);

        _sut.MissedCount.Should().Be(0);
        _sut.MissedWordsHeader.Should().Be("Words You Missed (0 of 0)");
    }

    [Theory]
    [InlineData(GameMode.Standard, "Standard")]
    [InlineData(GameMode.BigBoard, "Big Board")]
    [InlineData(GameMode.SuperBoard, "Super Board")]
    public void LoadResults_SetsReadableModeName(GameMode mode, string expected)
    {
        GameRound round = new(CreateTestBoard(), TimeSpan.FromMinutes(3), 4, mode);

        _sut.LoadResults(round);

        _sut.ModeName.Should().Be(expected);
    }

    private static GameRound CreateCompletedRound()
    {
        GameRound round = new(CreateTestBoard(), TimeSpan.FromMinutes(3), 3);
        round.AddWordResult(new WordResult("CAT", WordStatus.Valid, 1));
        round.AddWordResult(new WordResult("TESTING", WordStatus.Valid, 5));
        return round;
    }

    private static GameBoard CreateTestBoard()
    {
        string[] letters = ["A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L", "M", "N", "O", "P"];
        BoardCell[][] cells = new BoardCell[4][];
        for (int row = 0; row < 4; row++)
        {
            cells[row] = new BoardCell[4];
            for (int col = 0; col < 4; col++)
            {
                int i = (row * 4) + col;
                cells[row][col] = new BoardCell(letters[i], row, col);
            }
        }

        return new GameBoard(cells);
    }
}
