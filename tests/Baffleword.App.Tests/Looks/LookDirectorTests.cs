// <copyright file="LookDirectorTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Looks;

using Baffleword.App.Looks;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.Tests.ViewModels;
using Baffleword.App.ViewModels;
using Baffleword.Audio;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Repositories;
using Baffleword.Core.Services;
using Baffleword.Core.Setup;
using Baffleword.Fx;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// The look director: a round and its results show the scape of the round's play style, Settings keeps the look
/// showing (the menu look from the menu, the round's scape from the pause menu), and every other screen shows the menu
/// look. An Arcade run shows its world from its first frame, Endless the furthest world reached.
/// </summary>
public sealed class LookDirectorTests : IDisposable
{
    private readonly Mock<INavigationService> _navigation = new();
    private readonly Mock<ILookService> _looks = new();
    private readonly Mock<IAudioManager> _audio = new();
    private readonly FakeGameSession _session = new();
    private readonly List<IDisposable> _screens = [];
    private readonly LookDirector _sut;
    private ViewModelBase? _current;

    public LookDirectorTests()
    {
        _navigation.SetupGet(n => n.CurrentViewModel).Returns(() => _current);
        _audio.Setup(a => a.Music).Returns(new Mock<IMusicPlayer>().Object);
        _audio.Setup(a => a.SoundEffects).Returns(new Mock<ISoundEffectPlayer>().Object);
        _looks.Setup(l => l.ScapesFor(It.IsAny<ScapeFamily>())).Returns([]);
        _sut = new LookDirector(_navigation.Object, _session, _looks.Object);
    }

    public static TheoryData<GameSetup> Rounds() =>
    [
        GameSetup.Tournament(GameMode.Standard),
        GameSetup.Casual(GameMode.BigBoard),
        GameSetup.Custom(GameMode.SuperBoard, null, 4, hintsEnabled: true),
        GameSetup.Daily(GameMode.Standard, new DateOnly(2026, 10, 20)),
        GameSetup.Practice(GameMode.BigBoard, new BoardSeed(3UL)),
    ];

    [Fact]
    public void Starting_ShowsTheLookOfTheScreenAlreadyShowing()
    {
        _current = new MainMenuViewModel(_navigation.Object, new AllWorldsReached(), new Mock<IAppExit>().Object);

        _sut.Start();

        _looks.Verify(l => l.Show(LookContext.Menus), Times.Once);
    }

    [Theory]
    [MemberData(nameof(Rounds))]
    public void ARoundsResults_ShowTheScapeOfItsPlayStyle(GameSetup setup)
    {
        _sut.Start();
        _session.CurrentSetup = setup;

        Navigate(new RoundResultsViewModel(_navigation.Object, _session, new FakeClipboard(), NullLogger<RoundResultsViewModel>.Instance));

        _looks.Verify(l => l.Show(LookContext.Round(setup.Style)), Times.Once);
    }

    [Theory]
    [MemberData(nameof(Rounds))]
    public void ARound_ShowsTheScapeOfItsPlayStyle(GameSetup setup)
    {
        _sut.Start();
        _session.CurrentSetup = setup;

        Navigate(NewRound(setup));

        _looks.Verify(l => l.Show(LookContext.Round(setup.Style)), Times.Once);
    }

    [Fact]
    public void Settings_KeepsTheLookShowing_FromTheMenuOrFromThePauseMenu()
    {
        _sut.Start();
        _session.CurrentSetup = GameSetup.Casual(GameMode.Standard);
        Navigate(NewRound(_session.CurrentSetup));
        _looks.Invocations.Clear();

        Navigate(Settings());

        _looks.Verify(l => l.Show(It.IsAny<LookContext>()), Times.Never);
    }

    [Fact]
    public void LeavingARound_ForAnyOtherScreen_ShowsTheMenuLook()
    {
        _sut.Start();
        Navigate(NewRound(GameSetup.Tournament(GameMode.Standard)));
        _looks.Invocations.Clear();

        Navigate(new HowToPlayViewModel(_navigation.Object));

        _looks.Verify(l => l.Show(LookContext.Menus), Times.Once);
    }

    [Fact]
    public async Task AnArcadeLevelRun_ShowsItsWorld_FromTheFirstFrame_BeforeTheRunHasLoaded()
    {
        _sut.Start();
        var host = new ArcadeTestHost(launch: ArcadeLaunchRequest.LevelRun("glacier", ArcadeTestHost.Seed));
        using ArcadeGameViewModel level = host.OpenGame();

        Navigate(level);

        _looks.Verify(l => l.Show(LookContext.ArcadeWorld("glacier-peaks")), Times.Once);
        _looks.Verify(l => l.Show(LookContext.Menus), Times.Never, "the menu look never shows first");
        await level.Initialization;
    }

    [Fact]
    public async Task Endless_ShowsTheFurthestWorldReached_OrTheFirstWorld_AndTheHubTheMenuLook()
    {
        _sut.Start();
        var furthest = new ArcadeTestHost(launch: ArcadeLaunchRequest.Endless(ArcadeTestHost.Seed, "storm"));
        var first = new ArcadeTestHost(launch: ArcadeLaunchRequest.Endless(ArcadeTestHost.Seed));
        using ArcadeGameViewModel stormRun = furthest.OpenGame();
        using ArcadeGameViewModel firstRun = first.OpenGame();

        Navigate(stormRun);
        _looks.Verify(l => l.Show(LookContext.ArcadeWorld("storm-coast")), Times.Once);
        Navigate(firstRun);
        _looks.Verify(l => l.Show(LookContext.ArcadeWorld("verdant-meadow")), Times.Once, "a run with no world reached yet wears the first world");

        _looks.Invocations.Clear();
        using ArcadeHubViewModel hub = await furthest.HubAsync();
        Navigate(hub);
        _looks.Verify(l => l.Show(LookContext.Menus), Times.Once);
        await stormRun.Initialization;
        await firstRun.Initialization;
    }

    [Fact]
    public void AfterDisposal_NavigationNoLongerChangesTheLook()
    {
        _sut.Start();
        _sut.Dispose();
        _looks.Invocations.Clear();

        Navigate(NewRound(GameSetup.Tournament(GameMode.Standard)));

        _looks.Verify(l => l.Show(It.IsAny<LookContext>()), Times.Never);
    }

    [Fact]
    public void StartingTwice_FollowsNavigationOnce()
    {
        _sut.Start();
        _sut.Start();
        _looks.Invocations.Clear();

        Navigate(new HowToPlayViewModel(_navigation.Object));

        _looks.Verify(l => l.Show(LookContext.Menus), Times.Once);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _sut.Dispose();
        foreach (IDisposable screen in _screens)
        {
            screen.Dispose();
        }
    }

    private void Navigate(ViewModelBase screen)
    {
        _current = screen;
        _navigation.Raise(n => n.NavigationChanged += null, EventArgs.Empty);
    }

    private GameViewModel NewRound(GameSetup setup)
    {
        BoardCell[][] cells = [.. Enumerable.Range(0, 4).Select(r => Enumerable.Range(0, 4).Select(c => new BoardCell("A", r, c)).ToArray())];
        var engine = new Mock<IGameEngine>();
        engine.Setup(g => g.StartRound(It.IsAny<GameSetup>())).Returns(new GameRound(new GameBoard(cells), setup) { AllPossibleWords = ["AAA"], TotalPossibleWords = 1 });
        var round = new GameViewModel(
            engine.Object,
            _navigation.Object,
            new Mock<IAchievementService>().Object,
            new Mock<IAchievementRepository>().Object,
            new Mock<IHighScoreService>().Object,
            new Mock<IStatisticsService>().Object,
            _audio.Object,
            _session,
            new Mock<IToastService>().Object,
            NullFxService.Instance,
            StubDaily.Create(),
            NullLogger<GameViewModel>.Instance);
        _screens.Add(round);
        return round;
    }

    private SettingsViewModel Settings()
    {
        var settings = new SettingsViewModel(
            new Mock<ISettingsRepository>().Object,
            _navigation.Object,
            _audio.Object,
            new Mock<IThemeService>().Object,
            new Mock<IEffectsSettings>().Object,
            new Mock<IDisplaySettings>().Object,
            NullLogger<SettingsViewModel>.Instance);
        _screens.Add(settings);
        return settings;
    }
}
