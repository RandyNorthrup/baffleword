// <copyright file="PlayViewModelTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Looks;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.Tests.Looks;
using Baffleword.App.ViewModels;
using Baffleword.Core.Daily;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// The Play hub: a Tournament section with one card per board, each starting its setup, and nothing for play
/// styles that do not exist yet. The Daily and every play style have a scape picker (Casual and Custom
/// share one), one open at a time over the hub, which takes no input while it is.
/// </summary>
public sealed class PlayViewModelTests : IDisposable
{
    private static readonly LookCatalog _catalog = new LookCatalogLoader().Load(LookCatalogLoader.ShippedFolder);

    private readonly Mock<INavigationService> _navigation = new();
    private readonly FakeGameSession _session = new();
    private readonly List<PlayViewModel> _created = [];
    private readonly InMemorySettingsRepository _settings = new();
    private readonly ManualTimeProvider _clock = new(new DateTimeOffset(2026, 10, 27, 12, 0, 0, TimeSpan.Zero));
    private readonly LookService _looks;

    public PlayViewModelTests()
    {
        _looks = new LookService(_settings, new FakeLookAssetLoader(), new FakeLookTarget(), new FakeWorldProgress(), _clock, NullLogger<LookService>.Instance, () => _catalog);
        _looks.LoadAsync().GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        foreach (PlayViewModel created in _created)
        {
            created.Dispose();
        }

        _looks.Dispose();
    }

    [Fact]
    public void TheDailyAndEveryPlayStyle_HaveAScapePicker_CasualAndCustomSharingOne()
    {
        PlayViewModel sut = CreateSut();

        sut.DailyScape.Family.Should().Be(ScapeFamily.Daily);
        sut.Sections.Select(section => section.Scape).Should().Equal(sut.TournamentScape, sut.CasualScape, sut.CasualScape);
        sut.TournamentScape.ButtonText.Should().Be("Scape: Championship Hall");
        sut.CasualScape.ButtonText.Should().Be("Scape: Lazy Morning Café");
        sut.DailyScape.ButtonText.Should().Be("Scape: Daily Sunrise Terrace");
        new[] { sut.TournamentScape, sut.CasualScape, sut.DailyScape }.Should().OnlyContain(picker => picker.HasScapes);
    }

    [Fact]
    public void EachSectionsCards_FillTheirRow_AndEachMiniatureBoardHasWholePixelCells()
    {
        PlayViewModel sut = CreateSut();

        sut.Sections.Select(section => section.Columns).Should().Equal(3, 3, 1);
        sut.Sections.SelectMany(section => section.Cards).Should().OnlyContain(card => card.PreviewSize > 0 && card.PreviewSize <= 44 && (int)card.PreviewSize % card.GridSize == 0);
        sut.DailyCards.Should().HaveCount(3).And.OnlyContain(card => card.PreviewSize > 0 && card.PreviewSize <= 32 && (int)card.PreviewSize % card.GridSize == 0);
    }

    [Fact]
    public void OnePicker_IsOpenAtATime_OverTheHub_WhichTakesNoInputUntilItCloses()
    {
        PlayViewModel sut = CreateSut();
        sut.IsPickerOpen.Should().BeFalse();
        sut.IsHubEnabled.Should().BeTrue();

        sut.CasualScape.OpenCommand.Execute(null);
        sut.OpenPicker.Should().BeSameAs(sut.CasualScape);
        sut.IsPickerOpen.Should().BeTrue();
        sut.IsHubEnabled.Should().BeFalse("the hub behind the picker takes no input");
        sut.TournamentScape.OpenCommand.Execute(null);

        sut.OpenPicker.Should().BeSameAs(sut.TournamentScape);
        sut.CasualScape.IsOpen.Should().BeFalse("opening another picker closes the first");
        sut.TournamentScape.CloseCommand.Execute(null);
        sut.OpenPicker.Should().BeNull();
        sut.IsHubEnabled.Should().BeTrue();
    }

    [Fact]
    public async Task PickingAScape_FromTheHub_StoresIt_AndItsButtonShowsIt()
    {
        PlayViewModel sut = CreateSut();
        sut.TournamentScape.OpenCommand.Execute(null);

        sut.TournamentScape.Cards.Single(card => card.Id == "tournament-arena").PickCommand.Execute(null);
        await sut.TournamentScape.LastChoice;

        _settings.Values.Should().Contain(LookService.SettingKey(ScapeFamily.Tournament), "tournament-arena");
        sut.TournamentScape.ButtonText.Should().Be("Scape: Arena under the Lights");
        sut.OpenPicker.Should().BeNull("picking closes the picker");
    }

    [Fact]
    public void ANewDay_ReadsTheScapesAgain_SoASeasonOpeningShowsOnTheButtons()
    {
        var day = new DateOnly(2026, 10, 27);
        Mock<Baffleword.Core.Daily.IDailyService> daily = StubDaily.Mock(day);
        daily.SetupGet(d => d.Today).Returns(() => day);
        var sut = new PlayViewModel(_navigation.Object, _session, daily.Object, new FakeClipboard(), _looks, NullLogger<PlayViewModel>.Instance);
        _created.Add(sut);
        sut.CasualScape.ButtonText.Should().Be("Scape: Lazy Morning Café");

        day = new DateOnly(2026, 10, 28);
        _clock.SetUtcNow(new DateTimeOffset(2026, 10, 28, 0, 1, 0, TimeSpan.Zero));
        sut.Tick();

        sut.CasualScape.ButtonText.Should().Be("Scape: Marigold Night", "Marigold Night's window opens on 28 October");
    }

    // Paste puts the clipboard's code in the field, trimmed, and checks it as typed text is.
    [Fact]
    public async Task Paste_PutsTheClipboardsCodeInTheField()
    {
        string code = new BoardCode(GameMode.Standard, new BoardSeed(42UL)).Text;
        var clipboard = new FakeClipboard { Pasted = "  " + code + Environment.NewLine };
        var sut = new PlayViewModel(_navigation.Object, _session, StubDaily.Create(), clipboard, NoLooks.Service(), NullLogger<PlayViewModel>.Instance);
        _created.Add(sut);

        sut.BoardCode.PasteCommand.CanExecute(null).Should().BeTrue();
        await sut.BoardCode.PasteAsync();

        (sut.BoardCode.Text, sut.BoardCode.IsValid).Should().Be((code, true));
    }

    [Fact]
    public void WithoutTheLooks_TheHubHasNoScapeToPick()
    {
        var sut = new PlayViewModel(_navigation.Object, _session, StubDaily.Create(), new FakeClipboard(), NoLooks.Service(), NullLogger<PlayViewModel>.Instance);
        _created.Add(sut);

        new[] { sut.TournamentScape, sut.CasualScape, sut.DailyScape }.Should().OnlyContain(picker => !picker.HasScapes);
    }

    [Fact]
    public void Sections_AreTournamentFirst_ThenCasualAndCustom_WithNoPlaceholdersForLaterStyles()
    {
        PlayViewModel sut = CreateSut();

        sut.Sections.Select(section => section.Title).Should().Equal("Tournament", "Casual", "Custom");
        sut.Sections.Should().OnlyContain(section => !string.IsNullOrWhiteSpace(section.Description));
        sut.Sections[0].Cards.Should().OnlyContain(card => card.Setup.Style == PlayStyle.Tournament);
        sut.Sections[1].Cards.Should().OnlyContain(card => card.Setup.Style == PlayStyle.Casual);
        sut.Sections[2].Cards.Should().ContainSingle().Which.Setup.Style.Should().Be(PlayStyle.Custom);
        sut.Sections.SelectMany(section => section.Cards).Select(card => card.Setup.Style)
            .Should().NotContain([PlayStyle.Daily, PlayStyle.Arcade], "only implemented styles get a section");
    }

    [Fact]
    public void TournamentCards_AreTheThreeBoardsWithTheirOfficialRules()
    {
        IReadOnlyList<SetupCardViewModel> cards = CreateSut().Sections[0].Cards;

        cards.Select(card => card.Setup).Should().Equal(
            GameSetup.Tournament(GameMode.Standard),
            GameSetup.Tournament(GameMode.BigBoard),
            GameSetup.Tournament(GameMode.SuperBoard));
        cards.Select(card => card.Title).Should().Equal("Standard", "Big Board", "Super Board");
        cards.Select(card => card.GridText).Should().Equal("4 × 4", "5 × 5", "6 × 6");
        cards.Select(card => card.TimerText).Should().Equal("3:00", "3:00", "4:00");
        cards.Select(card => card.MinimumLengthText).Should().Equal("3+ letters", "4+ letters", "4+ letters");
        cards.Select(card => card.PreviewCells.Count).Should().Equal(16, 25, 36);
        cards.Should().OnlyContain(card => !string.IsNullOrWhiteSpace(card.Description) && !card.Description.Contains('\n', StringComparison.Ordinal));
    }

    [Fact]
    public void Card_AutomationName_SaysWhatItStarts()
    {
        SetupCardViewModel superBoard = CreateSut().Sections[0].Cards[2];

        superBoard.AutomationName.Should().Be("Play Super Board: 6 by 6 board, 4:00 timer, words of 4 or more letters");
    }

    [Theory]
    [InlineData(0, GameMode.Standard)]
    [InlineData(1, GameMode.BigBoard)]
    [InlineData(2, GameMode.SuperBoard)]
    public void PlayCommand_SelectsTheCardsSetupThenOpensTheGame(int cardIndex, GameMode board)
    {
        PlayViewModel sut = CreateSut();
        var order = new List<string>();
        _navigation.Setup(n => n.NavigateTo<GameViewModel>()).Callback(() => order.Add($"game with {_session.CurrentSetup.Board}"));

        sut.Sections[0].Cards[cardIndex].PlayCommand.Execute(null);

        _session.Selected.Should().Equal(GameSetup.Tournament(board));
        order.Should().Equal($"game with {board}");
    }

    [Fact]
    public void PlayCommand_ClickedTwice_StartsOneRound()
    {
        var pending = new TaskCompletionSource();
        var session = new Mock<IGameSession>();
        session.Setup(s => s.SelectAsync(It.IsAny<GameSetup>())).Returns(pending.Task);
        session.Setup(s => s.LoadLastSetupAsync()).ReturnsAsync((GameSetup?)null);
        using var sut = new PlayViewModel(_navigation.Object, session.Object, StubDaily.Create(), new FakeClipboard(), NoLooks.Service(), NullLogger<PlayViewModel>.Instance);

        sut.Sections[0].Cards[0].PlayCommand.Execute(null);
        sut.Sections[0].Cards[1].PlayCommand.Execute(null);
        pending.SetResult();

        session.Verify(s => s.SelectAsync(It.IsAny<GameSetup>()), Times.Once);
        _navigation.Verify(n => n.NavigateTo<GameViewModel>(), Times.Once);
    }

    [Fact]
    public void PlayCommand_WhenSelectingFails_StaysOnTheHubAndCanTryAgain()
    {
        var session = new Mock<IGameSession>();
        session.SetupSequence(s => s.SelectAsync(It.IsAny<GameSetup>()))
            .ThrowsAsync(new InvalidOperationException("boom"))
            .Returns(Task.CompletedTask);
        session.Setup(s => s.LoadLastSetupAsync()).ReturnsAsync((GameSetup?)null);
        var errors = new ErrorBannerViewModel();
        using var sut = new PlayViewModel(_navigation.Object, session.Object, StubDaily.Create(), new FakeClipboard(), NoLooks.Service(), NullLogger<PlayViewModel>.Instance, errors);

        sut.Sections[0].Cards[0].PlayCommand.Execute(null);
        _navigation.Verify(n => n.NavigateTo<GameViewModel>(), Times.Never);
        errors.Message.Should().Be("Couldn't start the round. Try again.", "the failure is said, not swallowed");
        errors.IsShown.Should().BeTrue();

        sut.Sections[0].Cards[0].PlayCommand.Execute(null);
        _navigation.Verify(n => n.NavigateTo<GameViewModel>(), Times.Once);
    }

    /// <summary>
    /// Pressing a Play card pre-loads its round's look before the round's screen opens.
    /// </summary>
    [Fact]
    public void PressingAPlayCard_PreloadsItsRoundsLook_BeforeTheRoundOpens()
    {
        var looks = new Mock<ILookService>();
        looks.Setup(l => l.ScapesFor(It.IsAny<ScapeFamily>())).Returns([]);
        var order = new List<string>();
        looks.Setup(l => l.Preload(It.IsAny<LookContext>())).Callback<LookContext>(context => order.Add($"preload {context.Family}"));
        _navigation.Setup(n => n.NavigateTo<GameViewModel>()).Callback(() => order.Add("open the round"));
        using var sut = new PlayViewModel(_navigation.Object, _session, StubDaily.Create(), new FakeClipboard(), looks.Object, NullLogger<PlayViewModel>.Instance);

        sut.Sections[1].Cards[0].PlayCommand.Execute(null);

        order.Should().Equal($"preload {ScapeFamily.Casual}", "open the round");
    }

    /// <summary>
    /// Dailies that can't be read say so in the error banner.
    /// </summary>
    [Fact]
    public void TodaysDailies_ThatCannotBeLoaded_SaySo()
    {
        Mock<IDailyService> daily = StubDaily.Mock(StubDaily.Today);
        daily.Setup(d => d.GetDayAsync(It.IsAny<DateOnly>())).ThrowsAsync(new InvalidOperationException("database locked"));
        var errors = new ErrorBannerViewModel();

        using var sut = new PlayViewModel(_navigation.Object, _session, daily.Object, new FakeClipboard(), NoLooks.Service(), NullLogger<PlayViewModel>.Instance, errors);

        errors.Message.Should().Be("Today's Dailies couldn't be loaded.");
        errors.IsShown.Should().BeTrue();
        sut.LoadTask.IsCompletedSuccessfully.Should().BeTrue("the hub still opens");
    }

    [Fact]
    public void BackCommand_ReturnsToTheMainMenu()
    {
        CreateSut().BackCommand.Execute(null);

        _navigation.Verify(n => n.NavigateTo<MainMenuViewModel>(), Times.Once);
        _session.Selected.Should().BeEmpty();
    }

    [Fact]
    public void TheArcadeCard_OpensTheArcadeHub_WithoutSelectingAClassicSetup()
    {
        PlayViewModel sut = CreateSut();

        sut.ArcadeCommand.Execute(null);

        _navigation.Verify(n => n.NavigateTo<ArcadeHubViewModel>(), Times.Once);
        _session.Selected.Should().BeEmpty("the Arcade has its own hub and runs");
        sut.Sections.Select(section => section.Title).Should().NotContain(PlayViewModel.ArcadeTitle, "the Arcade card is not a setup card");
    }

    [Fact]
    public async Task LastPlayedSetup_MarksItsCardOnly()
    {
        _session.LastSetup = GameSetup.Tournament(GameMode.BigBoard);

        PlayViewModel sut = CreateSut();
        await sut.LoadTask;

        sut.Sections[0].Cards.Select(card => card.IsLastPlayed).Should().Equal(false, true, false);
    }

    [Fact]
    public async Task LastPlayedSetup_NotOnTheHub_MarksNoCard()
    {
        _session.LastSetup = GameSetup.Tournament(GameMode.BigBoard, new BoardSeed(42UL));

        PlayViewModel sut = CreateSut();
        await sut.LoadTask;

        sut.Sections[0].Cards.Should().OnlyContain(card => !card.IsLastPlayed);
    }

    [Fact]
    public void Constructor_ThrowsOnNullDependencies()
    {
        ((Action)(() => _ = new PlayViewModel(null!, _session, StubDaily.Create(), new FakeClipboard(), NoLooks.Service(), NullLogger<PlayViewModel>.Instance))).Should().Throw<ArgumentNullException>().WithParameterName("navigation");
        ((Action)(() => _ = new PlayViewModel(_navigation.Object, null!, StubDaily.Create(), new FakeClipboard(), NoLooks.Service(), NullLogger<PlayViewModel>.Instance))).Should().Throw<ArgumentNullException>().WithParameterName("session");
        ((Action)(() => _ = new PlayViewModel(_navigation.Object, _session, StubDaily.Create(), new FakeClipboard(), null!, NullLogger<PlayViewModel>.Instance))).Should().Throw<ArgumentNullException>().WithParameterName("looks");
        ((Action)(() => _ = new PlayViewModel(_navigation.Object, _session, StubDaily.Create(), new FakeClipboard(), NoLooks.Service(), null!))).Should().Throw<ArgumentNullException>().WithParameterName("logger");
    }

    [Fact]
    public void CasualCards_AreTheThreeBoards_UntimedWithHints()
    {
        IReadOnlyList<SetupCardViewModel> cards = CreateSut().Sections[1].Cards;

        cards.Select(card => card.Setup).Should().Equal(
            GameSetup.Casual(GameMode.Standard),
            GameSetup.Casual(GameMode.BigBoard),
            GameSetup.Casual(GameMode.SuperBoard));
        cards.Should().OnlyContain(card => card.TimerText == "No timer" && card.ShowsHints && card.HintsText == "On" && card.ActionText == "Play");
        cards[0].AutomationName.Should().Be("Play Standard: 4 by 4 board, no timer, words of 3 or more letters, hints on");
    }

    [Fact]
    public async Task ACasualCard_StartsItsUntimedRound()
    {
        PlayViewModel sut = CreateSut();
        await sut.LoadTask;

        sut.Sections[1].Cards[2].PlayCommand.Execute(null);

        _session.Selected.Should().Equal(GameSetup.Casual(GameMode.SuperBoard));
        _navigation.Verify(n => n.NavigateTo<GameViewModel>(), Times.Once);
    }

    [Fact]
    public async Task TheCustomCard_OpensTheSetupScreen_WithoutStartingARound()
    {
        PlayViewModel sut = CreateSut();
        await sut.LoadTask;

        sut.CustomCardViewModel.ActionText.Should().Be("Set Up");
        sut.CustomCardViewModel.PlayCommand.Execute(null);

        _navigation.Verify(n => n.NavigateTo<CustomSetupViewModel>(), Times.Once);
        _navigation.Verify(n => n.NavigateTo<GameViewModel>(), Times.Never);
        _session.Selected.Should().BeEmpty();
    }

    [Fact]
    public async Task TheCustomCard_ShowsTheLastCustomRules_AndIsMarkedWhenTheyWerePlayedLast()
    {
        GameSetup custom = GameSetup.Custom(GameMode.BigBoard, null, 5, hintsEnabled: false);
        await _session.SelectAsync(custom);

        PlayViewModel sut = CreateSut();
        await sut.LoadTask;

        SetupCardViewModel card = sut.Sections[2].Cards.Single();
        card.Setup.Should().Be(custom);
        card.GridText.Should().Be("5 × 5");
        card.TimerText.Should().Be("No timer");
        card.MinimumLengthText.Should().Be("5+ letters");
        card.HintsText.Should().Be("Off");
        card.IsLastPlayed.Should().BeTrue();
        sut.Sections.Take(2).SelectMany(section => section.Cards).Should().OnlyContain(c => !c.IsLastPlayed);
    }

    [Fact]
    public async Task TheCustomCard_WithoutLastRules_ShowsTheDefaults()
    {
        PlayViewModel sut = CreateSut();
        await sut.LoadTask;

        sut.CustomCardViewModel.Setup.Should().Be(CustomRules.DefaultSetup);
        sut.CustomCardViewModel.IsLastPlayed.Should().BeFalse();
    }

    [Fact]
    public void TournamentCards_ShowNoHintsRule()
    {
        CreateSut().Sections[0].Cards.Should().OnlyContain(card => !card.ShowsHints);
    }

    private PlayViewModel CreateSut()
    {
        var sut = new PlayViewModel(_navigation.Object, _session, StubDaily.Create(), new FakeClipboard(), _looks, NullLogger<PlayViewModel>.Instance);
        _created.Add(sut);
        return sut;
    }
}
