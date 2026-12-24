// <copyright file="RoundResultsVariantsTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Navigation;
using Baffleword.App.ViewModels;
using Baffleword.Core.Models;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// Results per play style: Casual leads with completion and hints, Custom shows its rules, and the New High Score
/// banner never appears for an unranked round.
/// </summary>
public sealed class RoundResultsVariantsTests
{
    private readonly Mock<INavigationService> _navigation = new();
    private readonly RoundResultsViewModel _sut;

    public RoundResultsVariantsTests()
    {
        _sut = new RoundResultsViewModel(_navigation.Object, new FakeGameSession(), new FakeClipboard(), NullLogger<RoundResultsViewModel>.Instance);
    }

    [Fact]
    public void CasualResults_LeadWithCompletionAndHints()
    {
        GameRound round = Round(GameSetup.Casual(GameMode.BigBoard), found: 3, total: 4);
        round.RecordHint();
        round.RecordHint();

        _sut.LoadResults(round);

        _sut.IsCasual.Should().BeTrue();
        _sut.IsScoreFirst.Should().BeFalse("Casual results lead with completion, not the score");
        _sut.CompletionPercentage.Should().Be(75);
        _sut.CompletionFraction.Should().Be(0.75);
        _sut.FoundOfTotalText.Should().Be("3 of 4 words");
        _sut.ShowsHints.Should().BeTrue();
        _sut.HintsUsedText.Should().Be("2 hints used");
        _sut.TitleText.Should().Be("Board Finished!");
        _sut.SubtitleText.Should().Be("Casual · Big Board");
        _sut.IsRanked.Should().BeFalse();
        _sut.UnrankedNote.Should().StartWith("Casual rounds are unranked");
        _sut.IsFullSweep.Should().BeFalse();
    }

    [Fact]
    public void ACasualFullSweep_IsCelebrated()
    {
        _sut.LoadResults(Round(GameSetup.Casual(GameMode.Standard), found: 4, total: 4));

        _sut.IsFullSweep.Should().BeTrue();
        _sut.TitleText.Should().Be("Board Cleared!");
        _sut.HintsUsedText.Should().Be("No hints used");
    }

    [Fact]
    public void CustomResults_ShowTheRules_AndCanGoBackToChangeThem()
    {
        GameSetup custom = GameSetup.Custom(GameMode.SuperBoard, TimeSpan.FromMinutes(10), 5, hintsEnabled: true);
        GameRound round = Round(custom, found: 1, total: 4);
        round.RecordHint();

        _sut.LoadResults(round);

        _sut.IsCustom.Should().BeTrue();
        _sut.IsScoreFirst.Should().BeTrue();
        _sut.RulesText.Should().Be("6 × 6 · 10:00 timer · words of 5+ letters · hints on");
        _sut.ShowsHints.Should().BeTrue();
        _sut.HintsUsedText.Should().Be("1 hint used");
        _sut.TitleText.Should().Be("Round Complete!");
        _sut.EditRulesCommand.CanExecute(null).Should().BeTrue();

        _sut.EditRulesCommand.Execute(null);

        _navigation.Verify(n => n.NavigateTo<CustomSetupViewModel>(), Times.Once);
    }

    [Theory]
    [InlineData(PlayStyle.Casual)]
    [InlineData(PlayStyle.Custom)]
    public void TheNewHighScoreBanner_NeverShowsForAnUnrankedRound(PlayStyle style)
    {
        GameSetup setup = style == PlayStyle.Casual
            ? GameSetup.Casual(GameMode.Standard)
            : GameSetup.Custom(GameMode.Standard, null, 3, hintsEnabled: false);

        _sut.LoadResults(Round(setup, found: 2, total: 4), isNewHighScore: true);

        _sut.IsNewHighScore.Should().BeFalse();
        _sut.IsRanked.Should().BeFalse();
    }

    [Fact]
    public void TournamentResults_KeepTheirHighScoreBanner_AndShowNoRulesOrHints()
    {
        _sut.LoadResults(Round(GameSetup.Tournament(GameMode.Standard), found: 2, total: 4), isNewHighScore: true);

        _sut.IsNewHighScore.Should().BeTrue();
        _sut.IsRanked.Should().BeTrue();
        _sut.IsCustom.Should().BeFalse();
        _sut.RulesText.Should().BeEmpty();
        _sut.ShowsHints.Should().BeFalse();
        _sut.UnrankedNote.Should().BeEmpty();
        _sut.TitleText.Should().Be("Round Complete!");
        _sut.EditRulesCommand.CanExecute(null).Should().BeFalse();
    }

    private static GameRound Round(GameSetup setup, int found, int total)
    {
        BoardCell[][] cells = [.. Enumerable.Range(0, 4).Select(r => Enumerable.Range(0, 4).Select(c => new BoardCell("A", r, c)).ToArray())];
        var round = new GameRound(new GameBoard(cells), setup);
        string[] words = ["ABLE", "BALE", "CAFE", "DALE"];
        foreach (string word in words.Take(found))
        {
            round.AddWordResult(new WordResult(word, WordStatus.Valid, 1));
        }

        round.AllPossibleWords = words.Take(total).ToList();
        round.TotalPossibleWords = total;
        return round;
    }
}
