// <copyright file="RoundResultsBoardCodeTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Navigation;
using Baffleword.App.ViewModels;
using Baffleword.Core.Daily;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// The results screen in M4: a round's board as a board code with Copy (never for a Daily or a Practice of one); a
/// Daily's streak, Share (the exact share text) and Practice This Board in place of New Round; and the labels of
/// board-code and Practice rounds.
/// </summary>
public sealed class RoundResultsBoardCodeTests
{
    private static readonly DateOnly _today = new(2026, 10, 20);

    private readonly Mock<INavigationService> _navigation = new();
    private readonly FakeGameSession _session = new();
    private readonly FakeClipboard _clipboard = new();
    private readonly RoundResultsViewModel _sut;

    public RoundResultsBoardCodeTests()
    {
        _sut = new RoundResultsViewModel(_navigation.Object, _session, _clipboard, NullLogger<RoundResultsViewModel>.Instance);
    }

    [Fact]
    public void EveryRound_ShowsItsBoardCode_AndCopyPutsItOnTheClipboard()
    {
        var seed = new BoardSeed(0x0123456789ABCDEFUL);
        _sut.LoadResults(Round(GameSetup.Tournament(GameMode.BigBoard), seed));

        _sut.HasBoardCode.Should().BeTrue();
        _sut.BoardCodeText.Should().Be(new BoardCode(GameMode.BigBoard, seed).Text).And.StartWith("5-");
        _sut.CopyStatusText.Should().BeEmpty();

        _sut.CopyBoardCodeCommand.Execute(null);

        _clipboard.Copied.Should().Equal(_sut.BoardCodeText);
        _sut.CopyStatusText.Should().Be(RoundResultsViewModel.CodeCopiedText);
        BoardCode.Parse(_clipboard.Text!).Should().Be(new BoardCode(GameMode.BigBoard, seed), "the copied code replays this exact board");
    }

    [Fact]
    public void WhenTheClipboardFails_ThePlayerIsTold()
    {
        _clipboard.Fails = true;
        _sut.LoadResults(Round(GameSetup.Tournament(GameMode.Standard), new BoardSeed(5UL)));

        _sut.CopyBoardCodeCommand.Execute(null);

        _sut.CopyStatusText.Should().Be(RoundResultsViewModel.CopyFailedText);
    }

    [Fact]
    public void ARoundWithoutASeed_HasNoCodeToCopy()
    {
        _sut.LoadResults(Round(GameSetup.Tournament(GameMode.Standard), seed: null));

        _sut.HasBoardCode.Should().BeFalse();
        _sut.BoardCodeText.Should().BeEmpty();
        _sut.CopyBoardCodeCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public void ADailyAndAPracticeOfIt_NeverShowTheirBoardAsACode()
    {
        BoardSeed seed = DailySeed.For(_today, GameMode.Standard);
        GameRound daily = Round(GameSetup.Daily(GameMode.Standard, _today), seed);
        _sut.LoadResults(daily, isNewHighScore: false, Completion(daily, new DailyStreak(1, 1, _today)));

        _sut.HasBoardCode.Should().BeFalse("a code would let someone play today's Daily before their own attempt");
        _sut.BoardCodeText.Should().BeEmpty();
        _sut.CopyBoardCodeCommand.CanExecute(null).Should().BeFalse();
        _sut.CopyBoardCodeCommand.Execute(null);
        _clipboard.Copied.Should().BeEmpty();
        _sut.PracticeCommand.CanExecute(null).Should().BeTrue("Practice still replays the board, without showing its code");

        _sut.LoadResults(Round(GameSetup.Practice(GameMode.Standard, seed), seed));

        _sut.HasBoardCode.Should().BeFalse("a Practice replays today's Daily board");
        _sut.BoardCodeText.Should().BeEmpty();

        _sut.LoadResults(Round(GameSetup.Tournament(GameMode.Standard, seed), seed));

        _sut.HasBoardCode.Should().BeTrue("a board-code round shows the code it was played from");
    }

    [Fact]
    public void ACompletedDaily_ShowsItsStreak_AndShareCopiesTheExactShareText()
    {
        GameRound round = Round(GameSetup.Daily(GameMode.Standard, _today), DailySeed.For(_today, GameMode.Standard), ("STRAIN", 3), ("STAR", 1));
        DailyCompletion completion = Completion(round, new DailyStreak(5, 12, _today));

        _sut.LoadResults(round, isNewHighScore: false, completion);

        _sut.IsDaily.Should().BeTrue();
        _sut.TitleText.Should().Be("Daily Complete!");
        _sut.SubtitleText.Should().Be("Daily · Standard · Tuesday, October 20");
        _sut.StreakText.Should().Be("5-day streak");
        _sut.BestStreakText.Should().Be("Best 12");
        _sut.IsDailyComplete.Should().BeTrue();
        _sut.IsRanked.Should().BeTrue();

        _sut.ShareCommand.Execute(null);

        _clipboard.Text.Should().Be(
            "Baffleword Daily 2026-10-20 · 4×4\n"
            + "4 pts · 2/40 words (5%)\n"
            + "\U0001F7E8⬜⬜⬜⬜⬜\n"
            + "Longest: 6 letters · Streak \U0001F525 5");
        _sut.ShareStatusText.Should().Be(RoundResultsViewModel.ShareCopiedText);
    }

    [Fact]
    public void ADaily_HasNoNewRound_ButPracticeReplaysItsBoardUnranked()
    {
        BoardSeed seed = DailySeed.For(_today, GameMode.SuperBoard);
        GameRound round = Round(GameSetup.Daily(GameMode.SuperBoard, _today), seed);
        _sut.LoadResults(round, isNewHighScore: false, Completion(round, new DailyStreak(1, 1, _today)));

        _sut.NewRoundCommand.CanExecute(null).Should().BeFalse();
        _sut.NewRoundCommand.Execute(null);
        _session.Selected.Should().BeEmpty("a Daily never starts again from its results");

        _sut.PracticeCommand.Execute(null);

        _session.Selected.Should().Equal(GameSetup.Practice(GameMode.SuperBoard, seed));
        _navigation.Verify(n => n.NavigateTo<GameViewModel>(), Times.Once);
    }

    [Fact]
    public void BackToPlay_OpensThePlayHub()
    {
        _sut.PlayHubCommand.Execute(null);

        _navigation.Verify(n => n.NavigateTo<PlayViewModel>(), Times.Once);
    }

    [Fact]
    public void AnotherRound_HasNoShare_NoPractice_AndNoStreak()
    {
        _sut.LoadResults(Round(GameSetup.Tournament(GameMode.Standard), new BoardSeed(3UL)), isNewHighScore: false, Completion(Round(GameSetup.Daily(GameMode.Standard, _today), DailySeed.For(_today, GameMode.Standard)), new DailyStreak(1, 1, _today)));

        _sut.IsDaily.Should().BeFalse();
        _sut.HasShareText.Should().BeFalse("a Daily record is only taken from a Daily round");
        _sut.ShareCommand.CanExecute(null).Should().BeFalse();
        _sut.PracticeCommand.CanExecute(null).Should().BeFalse();
        _sut.StreakText.Should().BeEmpty();
        _sut.IsDailyComplete.Should().BeFalse();
        _sut.NewRoundText.Should().Be("New Round");
    }

    [Fact]
    public void ABoardCodeRound_IsShownAsSeeded_AndPlayAgainReplaysTheSameBoard()
    {
        GameSetup coded = GameSetup.Tournament(GameMode.Standard, new BoardSeed(77UL));
        _sut.LoadResults(Round(coded, new BoardSeed(77UL)), isNewHighScore: true);

        _sut.SubtitleText.Should().Be("Seeded · Standard");
        _sut.NewRoundText.Should().Be("Play Again");
        _sut.IsNewHighScore.Should().BeTrue("a board-code round is ranked in the Seeded table");

        _sut.NewRoundCommand.Execute(null);
        _session.Selected.Should().Equal(coded);
    }

    [Fact]
    public void APractice_IsUnranked_AndSaysItNeverTouchesTheDailyRecords()
    {
        GameSetup practice = GameSetup.Practice(GameMode.Standard, DailySeed.For(_today, GameMode.Standard));
        _sut.LoadResults(Round(practice, practice.BoardSeed), isNewHighScore: true);

        _sut.SubtitleText.Should().Be("Practice · Standard");
        _sut.IsRanked.Should().BeFalse();
        _sut.IsNewHighScore.Should().BeFalse();
        _sut.UnrankedNote.Should().Contain("the Daily records").And.Contain("streak");
        _sut.NewRoundText.Should().Be("Play Again");
    }

    private static GameRound Round(GameSetup setup, BoardSeed? seed, params (string Word, int Points)[] words)
    {
        BoardCell[][] cells = [.. Enumerable.Range(0, 4).Select(r => Enumerable.Range(0, 4).Select(c => new BoardCell("A", r, c)).ToArray())];
        var round = new GameRound(new GameBoard(cells), setup) { BoardSeed = seed, TotalPossibleWords = 40, AllPossibleWords = [.. Enumerable.Range(0, 40).Select(i => "W" + i.ToString(System.Globalization.CultureInfo.InvariantCulture))] };
        foreach ((string word, int points) in words)
        {
            round.AddWordResult(new WordResult(word, WordStatus.Valid, points));
        }

        return round;
    }

    private static DailyCompletion Completion(GameRound round, DailyStreak streak) =>
        new(DailyResult.From(round, DailyOutcome.Completed, new DateTime(2026, 10, 20, 18, 3, 0, DateTimeKind.Utc)), streak, Recorded: true);
}
