// <copyright file="MusicDirectorTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Services;

using AwesomeAssertions;
using Baffleword.App.Credits;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.Tests.ViewModels;
using Baffleword.App.ViewModels;
using Baffleword.Audio;
using Baffleword.Core.Daily;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Repositories;
using Baffleword.Core.Results;
using Baffleword.Core.Services;
using Baffleword.Core.Setup;
using Baffleword.Fx;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// Music per screen: the menu loop on the menu family, a focus loop per round in rotation, the results jingle with
/// the high-score fanfare on top, and no track changes for pause or for settings opened from the pause menu.
/// </summary>
public sealed class MusicDirectorTests : IDisposable
{
    private readonly Mock<INavigationService> _navigation = new();
    private readonly Mock<IAudioManager> _audioManager = new();
    private readonly FakeMusicPlayer _music = new();
    private readonly Mock<ISoundEffectPlayer> _sounds = new();
    private readonly List<IDisposable> _screens = [];
    private readonly MusicDirector _sut;
    private ViewModelBase? _current;

    public MusicDirectorTests()
    {
        _audioManager.Setup(a => a.Music).Returns(_music);
        _audioManager.Setup(a => a.SoundEffects).Returns(_sounds.Object);
        _navigation.SetupGet(n => n.CurrentViewModel).Returns(() => _current);
        _sut = new MusicDirector(_navigation.Object, _audioManager.Object, NullLogger<MusicDirector>.Instance);
        _sut.Start();
    }

    public static TheoryData<string> MenuFamily => new() { "main menu", "play hub", "custom setup", "high scores", "achievements", "statistics", "about", "how to play" };

    [Fact]
    public async Task BossMusicFollowsTheFightAndKeepsItsPhaseWhenReturningFromSettings()
    {
        var host = new ArcadeTestHost(ArcadeGameViewModelBossTests.BossCatalog(hp: 300), ArcadeLaunchRequest.LevelRun("meadow", ArcadeTestHost.Seed));
        using ArcadeGameViewModel game = await host.GameAsync();
        Show(game);
        _music.CurrentTrack.Should().Be(MusicTrack.BossMoleKing);
        host.TraceFreshWord(game);
        _music.CurrentTrack.Should().Be(MusicTrack.BossMoleKingPhase2);
        Show(Settings());
        Show(game);
        _music.Requests.Should().Equal(MusicTrack.BossMoleKing, MusicTrack.BossMoleKingPhase2);
    }

    [Fact]
    public void Constructor_ThrowsOnNullDependencies()
    {
        ((Action)(() => _ = new MusicDirector(null!, _audioManager.Object, NullLogger<MusicDirector>.Instance))).Should().Throw<ArgumentNullException>().WithParameterName("navigation");
        ((Action)(() => _ = new MusicDirector(_navigation.Object, null!, NullLogger<MusicDirector>.Instance))).Should().Throw<ArgumentNullException>().WithParameterName("audioManager");
        ((Action)(() => _ = new MusicDirector(_navigation.Object, _audioManager.Object, null!))).Should().Throw<ArgumentNullException>().WithParameterName("logger");
    }

    [Theory]
    [MemberData(nameof(MenuFamily))]
    public void MenuFamilyScreens_PlayTheMenuLoop(string screen)
    {
        Show(NewRound());
        _music.Requests.Clear();

        Show(MenuScreen(screen));

        _music.Requests.Should().Equal(MusicTrack.Menu);
        _music.CurrentTrack.Should().Be(MusicTrack.Menu);
    }

    [Fact]
    public void Start_PicksTheMusicForTheScreenAlreadyShown()
    {
        _current = MenuScreen("main menu");
        _music.StopMusic(TimeSpan.Zero);
        using var director = new MusicDirector(_navigation.Object, _audioManager.Object, NullLogger<MusicDirector>.Instance);

        director.Start();
        director.Start();

        _music.Requests.Should().Equal(MusicTrack.Menu);
    }

    [Fact]
    public void EachNewRound_RotatesThroughTheThreeFocusLoops()
    {
        List<MusicTrack> roundTracks = [];
        for (int round = 0; round < 4; round++)
        {
            Show(NewRound());
            roundTracks.Add(_music.CurrentTrack!.Value);
            Show(Results());
            _music.CurrentTrack.Should().Be(MusicTrack.ResultsClear);
        }

        roundTracks.Should().Equal(MusicTrack.Focus1, MusicTrack.Focus2, MusicTrack.Focus3, MusicTrack.Focus1);
    }

    [Fact]
    public void CasualAndCustomRounds_PlayTheFocusLoops()
    {
        Show(MenuScreen("custom setup"));
        _music.CurrentTrack.Should().Be(MusicTrack.Menu, "the Custom setup screen keeps the menu loop");

        Show(NewRound(GameSetup.Casual(GameMode.Standard)));
        _music.CurrentTrack.Should().Be(MusicTrack.Focus1, "Casual uses the focus tracks");
        Show(NewRound(GameSetup.Custom(GameMode.BigBoard, null, 4, hintsEnabled: true)));
        _music.CurrentTrack.Should().Be(MusicTrack.Focus2);
    }

    [Fact]
    public void DailyPracticeAndBoardCodeRounds_PlayTheFocusLoops()
    {
        Show(MenuScreen("play hub"));
        _music.CurrentTrack.Should().Be(MusicTrack.Menu, "the Play hub, Daily section and board code included, keeps the menu loop");

        Show(NewRound(GameSetup.Daily(GameMode.Standard, new DateOnly(2026, 10, 20))));
        _music.CurrentTrack.Should().Be(MusicTrack.Focus1, "a Daily uses the focus tracks");
        Show(NewRound(GameSetup.Practice(GameMode.BigBoard, new BoardSeed(3UL))));
        _music.CurrentTrack.Should().Be(MusicTrack.Focus2, "so does a Practice");
        Show(NewRound(GameSetup.Tournament(GameMode.SuperBoard, new BoardSeed(3UL))));
        _music.CurrentTrack.Should().Be(MusicTrack.Focus3, "and a board code");
    }

    [Fact]
    public void NumbersAndCipherRounds_PlayTheFocusLoops()
    {
        Show(NewRound(GameSetup.Tournament(GameMode.Standard, GameVariants.Numbers)));
        _music.CurrentTrack.Should().Be(MusicTrack.Focus1, "a Numbers round uses the focus tracks");
        Show(NewRound(GameSetup.Custom(GameMode.BigBoard, null, 4, hintsEnabled: true, GameVariants.Cipher)));
        _music.CurrentTrack.Should().Be(MusicTrack.Focus2, "so does a Cipher round");
        Show(NewRound(GameSetup.Tournament(GameMode.SuperBoard, new BoardSeed(3UL), GameVariants.Cipher)));
        _music.CurrentTrack.Should().Be(MusicTrack.Focus3, "and a Cipher board code");
    }

    [Fact]
    public void ACompletedDaily_GetsItsOwnDoneForTodayFlourish_OverTheJingle_Once()
    {
        Show(NewRound());
        RoundResultsViewModel results = Results();
        Show(results);

        results.LoadResults(DailyRound(), isNewHighScore: false, Completion(recorded: true));
        results.LoadResults(DailyRound(), isNewHighScore: false, Completion(recorded: true));

        _music.CurrentTrack.Should().Be(MusicTrack.ResultsClear);
        _sounds.Verify(s => s.Play(SoundEffect.DailyComplete), Times.Once, "a completed Daily plays its own flourish once per results screen");
        _sounds.Verify(s => s.Play(SoundEffect.NewHighScore), Times.Never, "the high-score tada is no longer borrowed");
        _music.Stingers.Should().BeEmpty("a Daily is not a new high score");
    }

    [Fact]
    public void ADailyAlreadyRecorded_OrAnyOtherRound_GetsNoFlourish()
    {
        RoundResultsViewModel daily = Results();
        Show(daily);
        daily.LoadResults(DailyRound(), isNewHighScore: false, Completion(recorded: false));
        RoundResultsViewModel tournament = Results();
        Show(tournament);
        tournament.LoadResults(CompletedRound(), isNewHighScore: false);

        _sounds.Verify(s => s.Play(SoundEffect.DailyComplete), Times.Never);
        _sounds.Verify(s => s.Play(SoundEffect.NewHighScore), Times.Never);
    }

    [Fact]
    public void PauseAndSettingsFromThePauseMenu_KeepTheRoundsLoop()
    {
        GameViewModel round = NewRound();
        Show(round);
        _music.Requests.Should().Equal(MusicTrack.Focus1);

        round.PauseCommand.Execute(null);
        Show(Settings());
        Show(round);
        round.ResumeCommand.Execute(null);

        _music.Requests.Should().Equal([MusicTrack.Focus1], "pause, settings and back never restart or switch the round's loop");
        _music.Stops.Should().Be(0);
        _music.CurrentTrack.Should().Be(MusicTrack.Focus1);
    }

    /// <summary>
    /// The director watches the Arcade's phase: a world cleared plays the results jingle over the
    /// run's loop, once.
    /// </summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task AnArcadeWorldCleared_PlaysTheResultsJingle_Once()
    {
        var host = new ArcadeTestHost(ArcadeTestHost.ShortWorld());
        using ArcadeGameViewModel run = await host.GameAsync();
        Show(run);
        host.TraceFreshWord(run);
        await host.PlayForAsync(run, TimeSpan.FromSeconds(61));
        run.ContinueCommand.Execute(null);
        run.NextLevelCommand.Execute(null);
        await Task.Yield();
        _music.Stingers.Should().BeEmpty("a level cleared is the fanfare's, not the jingle's");

        host.TraceFreshWord(run);
        await host.PlayForAsync(run, TimeSpan.FromSeconds(61));

        run.Phase.Should().Be(ArcadePhase.WorldCleared);
        _music.Stingers.Should().Equal(MusicTrack.ResultsClear);
    }

    /// <summary>
    /// A new Endless best plays the high-score fanfare over the run's loop; a run below the best
    /// doesn't.
    /// </summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task ANewEndlessBest_PlaysTheHighScoreFanfare_AndARunBelowItDoesNot()
    {
        var host = new ArcadeTestHost(launch: ArcadeLaunchRequest.Endless(ArcadeTestHost.Seed));
        using (ArcadeGameViewModel best = await host.GameAsync())
        {
            Show(best);
            host.TraceFreshWord(best);
            await host.PlayForAsync(best, TimeSpan.FromSeconds(120));
            best.Trophy.Should().Be(TrophyMoment.EndlessBest);
        }

        _music.Stingers.Should().Equal(MusicTrack.NewHighScore);
        using ArcadeGameViewModel below = await host.GameAsync();
        Show(below);
        await host.PlayForAsync(below, TimeSpan.FromSeconds(120));

        below.Phase.Should().Be(ArcadePhase.EndlessOver);
        _music.Stingers.Should().Equal([MusicTrack.NewHighScore], "a run below the best gets no fanfare");
    }

    [Fact]
    public async Task TheArcadeHub_PlaysTheMenuLoop_AndAnArcadeRun_AFocusLoopKeptThroughItsPauseMenu()
    {
        var host = new ArcadeTestHost();
        using ArcadeGameViewModel run = await host.GameAsync();

        using ArcadeHubViewModel hub = await host.HubAsync();
        Show(hub);
        _music.CurrentTrack.Should().Be(MusicTrack.Menu);
        Show(run);
        _music.CurrentTrack.Should().Be(MusicTrack.Focus1);
        Show(Settings());
        Show(run);

        _music.Requests.Should().Equal([MusicTrack.Menu, MusicTrack.Focus1], "back from the pause menu's settings is the same run");
    }

    [Fact]
    public void MenuToPlayHubAndBack_KeepsTheMenuLoopWithoutRestartingIt()
    {
        Show(MenuScreen("main menu"));
        Show(MenuScreen("play hub"));
        Show(MenuScreen("main menu"));

        _music.Requests.Should().Equal([MusicTrack.Menu], "the menu loop carries on through the Play hub");
        _music.Stops.Should().Be(0);
        _music.CurrentTrack.Should().Be(MusicTrack.Menu);
    }

    [Fact]
    public void SettingsFromTheMenu_KeepsTheMenuLoop()
    {
        Show(MenuScreen("main menu"));
        Show(Settings());
        Show(MenuScreen("main menu"));

        _music.Requests.Should().OnlyContain(track => track == MusicTrack.Menu);
        _music.CurrentTrack.Should().Be(MusicTrack.Menu);
    }

    [Fact]
    public void Results_PlayTheJingle_AndTheFanfareStingerOnANewHighScore()
    {
        Show(NewRound());
        RoundResultsViewModel results = Results();
        Show(results);

        results.LoadResults(CompletedRound(), isNewHighScore: true);
        results.LoadResults(CompletedRound(), isNewHighScore: true);

        _music.Requests[^1].Should().Be(MusicTrack.ResultsClear);
        _music.Stingers.Should().Equal([MusicTrack.NewHighScore], "the fanfare plays once, over the jingle");
    }

    [Fact]
    public void Results_WithoutANewHighScore_PlayOnlyTheJingle()
    {
        Show(NewRound());
        RoundResultsViewModel results = Results();
        Show(results);

        results.LoadResults(CompletedRound(), isNewHighScore: false);

        _music.CurrentTrack.Should().Be(MusicTrack.ResultsClear);
        _music.Stingers.Should().BeEmpty();
    }

    [Fact]
    public void Results_LoadedBeforeTheyAreShown_StillCelebrate()
    {
        RoundResultsViewModel results = Results();
        results.LoadResults(CompletedRound(), isNewHighScore: true);

        Show(results);

        _music.Stingers.Should().Equal(MusicTrack.NewHighScore);
    }

    [Fact]
    public void LeavingResults_StopsWatchingThem()
    {
        RoundResultsViewModel results = Results();
        Show(results);
        Show(MenuScreen("main menu"));

        results.LoadResults(CompletedRound(), isNewHighScore: true);

        _music.Stingers.Should().BeEmpty();
    }

    [Fact]
    public void Dispose_StopsFollowingNavigation()
    {
        _sut.Dispose();
        _sut.Dispose();

        Show(NewRound());

        _music.Requests.Should().BeEmpty();
    }

    public void Dispose()
    {
        _sut.Dispose();
        _music.Dispose();
        foreach (IDisposable screen in _screens)
        {
            screen.Dispose();
        }
    }

    private static GameRound CompletedRound()
    {
        BoardCell[][] cells = Enumerable.Range(0, 4)
            .Select(r => Enumerable.Range(0, 4).Select(c => new BoardCell("A", r, c)).ToArray())
            .ToArray();
        return new GameRound(new GameBoard(cells), TimeSpan.FromMinutes(3), 3);
    }

    private static GameRound DailyRound() => RoundOf(GameSetup.Daily(GameMode.Standard, new DateOnly(2026, 10, 20)));

    private static DailyCompletion Completion(bool recorded)
    {
        DailyResult result = DailyResult.From(DailyRound(), DailyOutcome.Completed, new DateTime(2026, 10, 20, 18, 3, 0, DateTimeKind.Utc));
        return new DailyCompletion(result, new DailyStreak(4, 9, result.Date), recorded);
    }

    private static GameRound RoundOf(GameSetup setup)
    {
        BoardCell[][] cells = Enumerable.Range(0, 4)
            .Select(r => Enumerable.Range(0, 4).Select(c => new BoardCell("A", r, c)).ToArray())
            .ToArray();
        return new GameRound(new GameBoard(cells), setup) { AllPossibleWords = ["AAA"], TotalPossibleWords = 1 };
    }

    private void Show(ViewModelBase screen)
    {
        _current = screen;
        _navigation.Raise(n => n.NavigationChanged += null, EventArgs.Empty);
    }

    private GameViewModel NewRound(GameSetup? setup = null)
    {
        var engine = new Mock<IGameEngine>();
        engine.Setup(g => g.StartRound(It.IsAny<GameSetup>())).Returns(setup is null ? CompletedRound() : RoundOf(setup));
        var round = new GameViewModel(
            engine.Object,
            _navigation.Object,
            new Mock<IAchievementService>().Object,
            new Mock<IAchievementRepository>().Object,
            new Mock<IHighScoreService>().Object,
            new Mock<IStatisticsService>().Object,
            _audioManager.Object,
            new FakeGameSession(),
            new Mock<IToastService>().Object,
            NullFxService.Instance,
            StubDaily.Create(),
            NullLogger<GameViewModel>.Instance);
        _screens.Add(round);
        return round;
    }

    private RoundResultsViewModel Results() => new(_navigation.Object, new FakeGameSession(), new FakeClipboard(), NullLogger<RoundResultsViewModel>.Instance);

    private SettingsViewModel Settings()
    {
        var settings = new SettingsViewModel(
            new Mock<ISettingsRepository>().Object,
            _navigation.Object,
            _audioManager.Object,
            new Mock<IThemeService>().Object,
            new Mock<IEffectsSettings>().Object,
            new Mock<IDisplaySettings>().Object,
            NullLogger<SettingsViewModel>.Instance);
        _screens.Add(settings);
        return settings;
    }

    private ViewModelBase MenuScreen(string name)
    {
        var achievements = new Mock<IAchievementService>();
        achievements.Setup(a => a.GetAllAchievements()).Returns([]);
        var statistics = new Mock<IStatisticsService>();
        statistics.Setup(s => s.GetStatisticsAsync()).ReturnsAsync(new GameStatistics());
        var highScores = new Mock<IHighScoreService>();
        highScores.Setup(h => h.GetTopScoresAsync(It.IsAny<HighScoreTable>(), It.IsAny<int>())).ReturnsAsync([]);
        var credits = new Mock<ICreditsSource>();
        credits.Setup(c => c.GetFiles()).Returns([]);
        return name switch
        {
            "main menu" => new MainMenuViewModel(_navigation.Object, new AllWorldsReached(), new Mock<IAppExit>().Object),
            "play hub" => new PlayViewModel(_navigation.Object, new FakeGameSession(), StubDaily.Create(), new FakeClipboard(), Baffleword.App.Tests.Looks.NoLooks.Service(), NullLogger<PlayViewModel>.Instance),
            "custom setup" => new CustomSetupViewModel(_navigation.Object, new FakeGameSession(), NullLogger<CustomSetupViewModel>.Instance),
            "high scores" => new HighScoresViewModel(highScores.Object, StubDaily.Create(), _navigation.Object, NullLogger<HighScoresViewModel>.Instance),
            "achievements" => new AchievementsViewModel(achievements.Object, _navigation.Object),
            "statistics" => new StatisticsViewModel(statistics.Object, _navigation.Object, NullLogger<StatisticsViewModel>.Instance),
            "about" => new AboutViewModel(_navigation.Object, credits.Object, new Mock<INoticesSource>().Object, new Mock<ILinkLauncher>().Object, NullLogger<AboutViewModel>.Instance),
            "how to play" => new HowToPlayViewModel(_navigation.Object),
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, "Unknown screen."),
        };
    }

    private sealed class FakeMusicPlayer : IMusicPlayer
    {
        public List<MusicTrack> Requests { get; } = [];

        public List<MusicTrack> Stingers { get; } = [];

        public int Stops { get; private set; }

        public bool IsMuted { get; set; }

        public float Volume { get; set; } = 1f;

        public bool IsPlaying => CurrentTrack is not null;

        public MusicTrack? CurrentTrack { get; private set; }

        public TimeSpan CrossfadeDuration { get; set; } = TimeSpan.FromSeconds(1.5);

        public float DuckingDb { get; set; } = -10f;

        public TimeSpan DuckAttack { get; set; }

        public TimeSpan DuckRelease { get; set; }

        public void LoadTracks(AudioBank bank)
        {
            // Nothing to load: the fake only records requests.
        }

        public void PlayTrack(MusicTrack track) => PlayTrack(track, CrossfadeDuration);

        public void PlayTrack(MusicTrack track, TimeSpan crossfade)
        {
            Requests.Add(track);
            CurrentTrack = track;
        }

        public void PlayStinger(MusicTrack track) => Stingers.Add(track);

        public void StopMusic(TimeSpan fadeOut)
        {
            Stops++;
            CurrentTrack = null;
        }

        public void Dispose()
        {
            // Nothing to release.
        }
    }
}
