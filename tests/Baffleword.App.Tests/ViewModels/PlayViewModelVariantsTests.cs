// <copyright file="PlayViewModelVariantsTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Navigation;
using Baffleword.App.ViewModels;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// The Play hub's Variants row: a Numbers card and a Cipher card, each on the board the player picks, playing the
/// official Tournament rules ranked in the variant's own table; and a Numbers or Cipher board code playing its variant.
/// </summary>
public sealed class PlayViewModelVariantsTests : IDisposable
{
    private static readonly string[] _boardLabels = ["4 × 4", "5 × 5", "6 × 6"];

    private readonly Mock<INavigationService> _navigation = new();
    private readonly FakeGameSession _session = new();
    private readonly List<PlayViewModel> _created = [];

    [Fact]
    public async Task TheVariantsRow_HasANumbersCardAndACipherCard_OnTheStandardBoardByDefault()
    {
        PlayViewModel sut = await HubAsync();

        sut.VariantCards.Select(card => (card.Variant, card.Title, card.Board, card.ActionText, card.RulesText)).Should().Equal(
            (GameVariants.Numbers, "Numbers", GameMode.Standard, "Play Numbers", "3:00 timer · 3+ letters"),
            (GameVariants.Cipher, "Cipher", GameMode.Standard, "Play Cipher", "3:00 timer · 3+ letters"));
        sut.VariantCards.Should().OnlyContain(card => card.Boards.Select(b => b.Label).SequenceEqual(_boardLabels));
        sut.VariantCards.Should().OnlyContain(card => card.Boards.Count(b => b.IsSelected) == 1 && card.Boards[0].IsSelected);
        sut.VariantCards.Should().OnlyContain(card => !card.IsLastPlayed);
    }

    [Theory]
    [InlineData(0, 2, GameMode.SuperBoard, GameVariants.Numbers, "4:00 timer · 4+ letters")]
    [InlineData(1, 1, GameMode.BigBoard, GameVariants.Cipher, "3:00 timer · 4+ letters")]
    public async Task PickingABoard_ThenPlay_StartsTheVariantUnderTournamentRules(int card, int chip, GameMode board, GameVariants variant, string rules)
    {
        PlayViewModel sut = await HubAsync();
        VariantCardViewModel chosen = sut.VariantCards[card];

        chosen.Boards[chip].IsSelected = true;
        chosen.PlayCommand.Execute(null);

        chosen.Board.Should().Be(board);
        chosen.RulesText.Should().Be(rules);
        chosen.Boards.Count(b => b.IsSelected).Should().Be(1, "picking a board leaves only that chip selected");
        _session.Selected.Should().Equal(GameSetup.Tournament(board, variant));
        _session.Selected[0].IsRanked.Should().BeTrue();
        HighScoreTable.For(_session.Selected[0]).Should().Be(HighScoreTable.Tournament(board, variant), "ranked in the variant's own table");
        _navigation.Verify(n => n.NavigateTo<GameViewModel>(), Times.Once);
    }

    [Fact]
    public async Task AVariantCard_OpensOnTheBoardItWasLastPlayedOn()
    {
        _session.LastSetup = GameSetup.Tournament(GameMode.SuperBoard, GameVariants.Cipher);

        PlayViewModel sut = await HubAsync();

        VariantCardViewModel cipher = sut.VariantCards.Single(card => card.Variant == GameVariants.Cipher);
        cipher.IsLastPlayed.Should().BeTrue();
        cipher.Board.Should().Be(GameMode.SuperBoard);
        cipher.Boards[2].IsSelected.Should().BeTrue();
        sut.VariantCards.Single(card => card.Variant == GameVariants.Numbers).IsLastPlayed.Should().BeFalse();
        sut.Sections.SelectMany(section => section.Cards).Should().OnlyContain(card => !card.IsLastPlayed, "no plain card was the last one played");
    }

    [Fact]
    public async Task AVariantBoardCode_PlaysItsBoardInItsVariant()
    {
        PlayViewModel sut = await HubAsync();
        var code = new BoardCode(GameMode.BigBoard, new BoardSeed(0xBADC0DEUL), GameVariants.Cipher);

        sut.BoardCode.Text = code.Text;

        sut.BoardCode.StatusText.Should().Be("Cipher · Big Board 5 × 5, ready to play: " + code.Text);
        sut.BoardCode.PlayCommand.Execute(null);
        _session.Selected.Should().Equal(GameSetup.Tournament(GameMode.BigBoard, code.Seed, GameVariants.Cipher));
        HighScoreTable.For(_session.Selected[0]).Should().Be(HighScoreTable.Seeded(GameMode.BigBoard, GameVariants.Cipher));
    }

    [Fact]
    public async Task ANumbersCodeBeingTyped_CountsToSixteenCharacters()
    {
        PlayViewModel sut = await HubAsync();

        sut.BoardCode.Text = "n4-0k3m";

        sut.BoardCode.IsError.Should().BeFalse();
        sut.BoardCode.StatusText.Should().Be("6 of 16 characters");
    }

    public void Dispose()
    {
        foreach (PlayViewModel created in _created)
        {
            created.Dispose();
        }
    }

    private async Task<PlayViewModel> HubAsync()
    {
        var sut = new PlayViewModel(_navigation.Object, _session, StubDaily.Create(), new FakeClipboard(), Baffleword.App.Tests.Looks.NoLooks.Service(), NullLogger<PlayViewModel>.Instance);
        _created.Add(sut);
        await sut.LoadTask;
        return sut;
    }
}
