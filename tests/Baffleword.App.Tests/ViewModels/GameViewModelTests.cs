// <copyright file="GameViewModelTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.Audio;
using Baffleword.Core.Exceptions;
using Baffleword.Core.Models;
using Baffleword.Core.Repositories;
using Baffleword.Core.Services;
using Baffleword.Core.Setup;
using Baffleword.Data;
using Baffleword.Data.Repositories;
using Baffleword.Fx;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

public sealed class GameViewModelTests : IDisposable
{
    private readonly Mock<IGameEngine> _gameEngine = new();
    private readonly Mock<INavigationService> _navigation = new();
    private readonly ErrorBannerViewModel _errors = new();
    private readonly Mock<IAchievementService> _achievementService = new();
    private readonly Mock<IAchievementRepository> _achievementRepository = new();
    private readonly Mock<IHighScoreService> _highScoreService = new();
    private readonly Mock<IStatisticsService> _statisticsService = new();
    private readonly Mock<IAudioManager> _audioManager = new();
    private readonly Mock<ISoundEffectPlayer> _soundEffects = new();
    private readonly FakeGameSession _session = new();
    private readonly Mock<IToastService> _toastService = new();
    private readonly RecordingFxService _effects = new();
    private readonly ManualTimeProvider _clock = new();
    private readonly GameRound _round;
    private readonly List<GameViewModel> _extraViewModels = [];
    private readonly List<BafflewordDatabase> _databases = [];
    private readonly string _databaseDirectory = Path.Combine(Path.GetTempPath(), "baffleword-app-tests", Guid.NewGuid().ToString("N"));
    private readonly GameViewModel _sut;

    public GameViewModelTests()
    {
        _round = new GameRound(CreateTestBoard(), TimeSpan.FromMinutes(3), 3, GameMode.Standard, _clock);
        _audioManager.Setup(a => a.SoundEffects).Returns(_soundEffects.Object);
        _gameEngine.Setup(g => g.StartRound(It.IsAny<GameSetup>()))
            .Returns(_round);
        _gameEngine.Setup(g => g.EndRound()).Returns(() =>
        {
            _round.State = GameRoundState.Ended;
            return _round;
        });
        _statisticsService.Setup(s => s.GetStatisticsAsync())
            .ReturnsAsync(new GameStatistics());
        _achievementService.Setup(a => a.CheckAchievements(It.IsAny<GameRound>(), It.IsAny<GameStatistics>()))
            .Returns([]);

        _sut = CreateViewModelCore(_gameEngine.Object, _session);
    }

    [Fact]
    public void Constructor_StartsRound()
    {
        _gameEngine.Verify(g => g.StartRound(GameSetup.Tournament(GameMode.Standard)), Times.Once);
    }

    [Fact]
    public void Constructor_SetsTimerDuration()
    {
        _sut.TimerDuration.Should().Be(TimeSpan.FromMinutes(3));
    }

    [Fact]
    public void Constructor_SetsTimeRemaining()
    {
        _sut.TimeRemaining.Should().Be(TimeSpan.FromMinutes(3));
    }

    [Fact]
    public void Constructor_SetsTimeRemainingText()
    {
        _sut.TimeRemainingText.Should().Be("3:00");
    }

    [Fact]
    public void Constructor_StartsClock()
    {
        _sut.IsClockRunning.Should().BeTrue();
    }

    [Theory]
    [InlineData(GameMode.Standard)]
    [InlineData(GameMode.BigBoard)]
    [InlineData(GameMode.SuperBoard)]
    public void Constructor_StartsTheRoundWithTheSessionsSetup(GameMode board)
    {
        GameSetup chosen = GameSetup.Tournament(board);
        var engine = new Mock<IGameEngine>();
        engine.Setup(g => g.StartRound(It.IsAny<GameSetup>()))
            .Returns((GameSetup setup) => new GameRound(CreateTestBoard(), setup, _clock));

        GameViewModel vm = CreateViewModel(engine.Object, new FakeGameSession(chosen));

        engine.Verify(g => g.StartRound(chosen), Times.Once);
        engine.Verify(g => g.StartRound(It.IsAny<TimeSpan>(), It.IsAny<int>(), It.IsAny<GameMode>()), Times.Never);
        vm.TimerDuration.Should().Be(chosen.TimerDuration!.Value);
    }

    [Fact]
    public void Constructor_WithNullSession_ThrowsArgumentNullException()
    {
        Action act = () => _ = CreateViewModelCore(_gameEngine.Object, null!);

        act.Should().Throw<ArgumentNullException>().WithParameterName("session");
    }

    [Fact]
    public void Constructor_StartsTheRoundBeforeItReturns()
    {
        // The board is on screen as soon as the game screen is: there is no asynchronous gap to race against.
        _sut.Initialization.IsCompletedSuccessfully.Should().BeTrue();
        _sut.Tiles.Should().HaveCount(16);
    }

    [Fact]
    public void Constructor_WhenTheRoundCannotStart_SaysSo_AndReturnsToThePlayHubOnlyAfterTheCurrentNavigation()
    {
        // The game screen is built inside NavigateTo<GameViewModel>(); navigating away from inside that call would
        // be overwritten when it finishes, so the way back to the Play hub is queued on the UI context instead.
        // The failure is said in the error banner, not swallowed.
        var engine = new Mock<IGameEngine>();
        engine.Setup(g => g.StartRound(It.IsAny<GameSetup>())).Throws(new InvalidOperationException("no board"));
        var navigation = new Mock<INavigationService>();
        var ui = new QueuedSynchronizationContext();

        GameViewModel vm = ui.Run(() => CreateViewModel(engine.Object, _session, navigation.Object));

        navigation.Verify(n => n.NavigateTo<PlayViewModel>(), Times.Never);
        ui.RunQueued();
        navigation.Verify(n => n.NavigateTo<PlayViewModel>(), Times.Once, "the Play hub, where the round was chosen and can be tried again");
        navigation.Verify(n => n.NavigateTo<MainMenuViewModel>(), Times.Never);
        _errors.IsShown.Should().BeTrue();
        _errors.Message.Should().Be("Couldn't start the round. Try again.");
        vm.Initialization.IsCompletedSuccessfully.Should().BeTrue();
        vm.IsClockRunning.Should().BeFalse();
    }

    [Fact]
    public void Constructor_WhenTheRoundCannotStart_AndTheScreenIsGoneFirst_DoesNotNavigate()
    {
        var engine = new Mock<IGameEngine>();
        engine.Setup(g => g.StartRound(It.IsAny<GameSetup>())).Throws(new InvalidOperationException("no board"));
        var navigation = new Mock<INavigationService>();
        var ui = new QueuedSynchronizationContext();

        GameViewModel vm = ui.Run(() => CreateViewModel(engine.Object, _session, navigation.Object));
        vm.Dispose();
        ui.RunQueued();

        navigation.Verify(n => n.NavigateTo<PlayViewModel>(), Times.Never);
        navigation.Verify(n => n.NavigateTo<MainMenuViewModel>(), Times.Never);
    }

    [Fact]
    public void Pause_SetsIsPaused()
    {
        _sut.PauseCommand.Execute(null);

        _sut.IsPaused.Should().BeTrue();
        _gameEngine.Verify(g => g.PauseRound(), Times.Once);
    }

    [Fact]
    public void Resume_ClearsIsPaused()
    {
        _sut.PauseCommand.Execute(null);
        _sut.ResumeCommand.Execute(null);

        _sut.IsPaused.Should().BeFalse();
        _gameEngine.Verify(g => g.ResumeRound(), Times.Once);
    }

    [Fact]
    public void PauseCommand_DuringPlay_CanExecute()
    {
        _sut.PauseCommand.CanExecute(null).Should().BeTrue();
    }

    [Fact]
    public async Task PauseCommand_WithoutARound_IsDisabledAndDoesNothing()
    {
        // Not started: the round could not start, so no round exists.
        var engine = new Mock<IGameEngine>();
        engine.Setup(g => g.StartRound(It.IsAny<GameSetup>())).Throws(new InvalidOperationException("no board"));
        engine.Setup(g => g.PauseRound()).Throws(new GameStateException("No active round to pause."));
        GameViewModel vm = CreateViewModel(engine.Object, _session);
        await vm.Initialization;

        bool canExecute = vm.PauseCommand.CanExecute(null);
        Action act = () => vm.PauseCommand.Execute(null);

        canExecute.Should().BeFalse();
        act.Should().NotThrow();
        engine.Verify(g => g.PauseRound(), Times.Never);
        vm.IsPaused.Should().BeFalse();
    }

    [Fact]
    public async Task PauseCommand_AfterRoundEnds_IsDisabledAndDoesNothing()
    {
        _clock.Advance(TimeSpan.FromMinutes(3));
        await _sut.OnClockTickAsync();
        _gameEngine.Setup(g => g.PauseRound()).Throws(new GameStateException("No active round to pause."));

        bool canExecute = _sut.PauseCommand.CanExecute(null);
        Action act = () => _sut.PauseCommand.Execute(null);

        canExecute.Should().BeFalse();
        act.Should().NotThrow();
        _gameEngine.Verify(g => g.PauseRound(), Times.Never);
        _sut.IsPaused.Should().BeFalse();
    }

    [Fact]
    public async Task PauseCommand_RaisesCanExecuteChanged_WhenRoundEnds()
    {
        int raised = 0;
        _sut.PauseCommand.CanExecuteChanged += (_, _) => raised++;

        _clock.Advance(TimeSpan.FromMinutes(3));
        await _sut.OnClockTickAsync();

        raised.Should().BeGreaterThan(0);
    }

    [Fact]
    public void Quit_NavigatesToMainMenu()
    {
        _gameEngine.Setup(g => g.CurrentRound).Returns(new GameRound(CreateTestBoard(), TimeSpan.FromMinutes(3), 3));
        _gameEngine.Setup(g => g.EndRound()).Returns(new GameRound(CreateTestBoard(), TimeSpan.FromMinutes(3), 3));

        _sut.QuitCommand.Execute(null);

        _navigation.Verify(n => n.NavigateTo<MainMenuViewModel>(), Times.Once);
    }

    [Fact]
    public void Score_InitiallyZero()
    {
        _sut.Score.Should().Be(0);
    }

    [Fact]
    public void IsPaused_InitiallyFalse()
    {
        _sut.IsPaused.Should().BeFalse();
    }

    [Fact]
    public void FoundWords_InitiallyEmpty()
    {
        _sut.FoundWords.Should().BeEmpty();
    }

    [Fact]
    public void GroupedFoundWords_InitiallyEmpty()
    {
        _sut.GroupedFoundWords.Should().BeEmpty();
    }

    [Fact]
    public void GroupedFoundWords_GroupsByWordLength()
    {
        _sut.FoundWords.Add(new WordResult("TREE", WordStatus.Valid, 1));
        _sut.FoundWords.Add(new WordResult("PLANT", WordStatus.Valid, 2));
        _sut.FoundWords.Add(new WordResult("FISH", WordStatus.Valid, 1));

        _sut.GroupedFoundWords.Should().HaveCount(2);
        _sut.GroupedFoundWords[0].HeaderText.Should().Be("5 Letters (1)");
        _sut.GroupedFoundWords[1].HeaderText.Should().Be("4 Letters (2)");
        _sut.GroupedFoundWords[1].Words.Select(word => word.Word).Should().Equal("FISH", "TREE");
    }

    [Fact]
    public void FoundWordGroup_HeaderText_SeparatesCountWithSpace()
    {
        var group = new FoundWordGroup(
            5,
            [
                new WordResult("PLANT", WordStatus.Valid, 2),
                new WordResult("STONE", WordStatus.Valid, 2),
                new WordResult("TREES", WordStatus.Valid, 2),
            ]);

        group.HeaderText.Should().Be("5 Letters (3)");
    }

    [Fact]
    public void DragSelection_ExtendsAdjacentTilesAndSubmitsWord()
    {
        _gameEngine.Setup(g => g.SubmitWord("ABF"))
            .Returns(new WordResult("ABF", WordStatus.Valid, 1));

        _sut.BeginDragSelection(_sut.Tiles[0]);
        _sut.ExtendDragSelection(_sut.Tiles[1]);
        _sut.ExtendDragSelection(_sut.Tiles[5]);

        _sut.CurrentWord.Should().Be("ABF");

        _sut.EndDragSelection();

        _gameEngine.Verify(g => g.SubmitWord("ABF"), Times.Once);
        _soundEffects.Verify(player => player.Play(SoundEffect.TileClick), Times.Exactly(3));
        _sut.CurrentWord.Should().BeEmpty();
        _sut.Tiles.Should().OnlyContain(tile => !tile.IsSelected);
    }

    [Fact]
    public void EndDragSelection_SingleTile_ClearsSelectionWithoutSubmitting()
    {
        // The engine would answer, so a regression would be visible as a call, sound and feedback.
        string originalFeedback = _sut.LastSubmissionFeedback;
        _gameEngine.Setup(g => g.SubmitWord(It.IsAny<string>()))
            .Returns(new WordResult("A", WordStatus.TooShort, 0));
        _sut.BeginDragSelection(_sut.Tiles[0]);

        _sut.EndDragSelection();

        _gameEngine.Verify(g => g.SubmitWord(It.IsAny<string>()), Times.Never);
        _soundEffects.Verify(player => player.Play(SoundEffect.WordValid), Times.Never);
        _soundEffects.Verify(player => player.Play(SoundEffect.WordInvalid), Times.Never);
        _sut.LastSubmissionFeedback.Should().Be(originalFeedback);
        _sut.IsDragging.Should().BeFalse();
        _sut.CurrentWord.Should().BeEmpty();
        _sut.Tiles.Should().OnlyContain(tile => !tile.IsSelected);
    }

    [Fact]
    public void EndDragSelection_TwoTiles_SubmitsAndShowsTooShortFeedback()
    {
        _gameEngine.Setup(g => g.SubmitWord("AB"))
            .Returns(new WordResult("AB", WordStatus.TooShort, 0));
        _sut.BeginDragSelection(_sut.Tiles[0]);
        _sut.ExtendDragSelection(_sut.Tiles[1]);

        _sut.EndDragSelection();

        _gameEngine.Verify(g => g.SubmitWord("AB"), Times.Once);
        _soundEffects.Verify(player => player.Play(SoundEffect.WordInvalid), Times.Once);
        _sut.LastSubmissionFeedback.Should().Be("Too short!");
    }

    [Fact]
    public void DragSelection_BacktrackingRemovesLastTile()
    {
        _sut.BeginDragSelection(_sut.Tiles[0]);
        _sut.ExtendDragSelection(_sut.Tiles[1]);

        _sut.ExtendDragSelection(_sut.Tiles[0]);

        _sut.CurrentWord.Should().Be("A");
        _sut.Tiles[0].IsSelected.Should().BeTrue();
        _sut.Tiles[1].IsSelected.Should().BeFalse();
    }

    [Fact]
    public void DragSelection_DoesNotStartWhenPaused()
    {
        _sut.PauseCommand.Execute(null);

        _sut.BeginDragSelection(_sut.Tiles[0]);

        _sut.IsDragging.Should().BeFalse();
        _sut.CurrentWord.Should().BeEmpty();
        _sut.Tiles[0].IsSelected.Should().BeFalse();
    }

    [Fact]
    public void EndDragSelection_AfterQuit_ClearsSelectionWithoutSubmitting()
    {
        _gameEngine.Setup(g => g.EndRound()).Returns(new GameRound(CreateTestBoard(), TimeSpan.FromMinutes(3), 3));

        _sut.BeginDragSelection(_sut.Tiles[0]);
        _sut.QuitCommand.Execute(null);

        Action act = _sut.EndDragSelection;

        act.Should().NotThrow();
        _gameEngine.Verify(g => g.SubmitWord(It.IsAny<string>()), Times.Never);
        _sut.IsDragging.Should().BeFalse();
        _sut.CurrentWord.Should().BeEmpty();
        _sut.Tiles.Should().OnlyContain(tile => !tile.IsSelected);
    }

    [Fact]
    public async Task OnClockTick_ReadsTimeRemainingFromRoundClock()
    {
        // 3:00 round, 7.3 s of play => 172.7 s left (not a fixed 100 ms step).
        _clock.Advance(TimeSpan.FromMilliseconds(7_300));

        await _sut.OnClockTickAsync();

        _sut.TimeRemaining.Should().Be(TimeSpan.FromMilliseconds(172_700));
        _sut.TimeRemainingText.Should().Be("2:52");
    }

    [Fact]
    public async Task OnClockTick_PlaysCountdownSoundsOncePerWholeSecond()
    {
        _clock.Advance(TimeSpan.FromSeconds(150)); // 30.0 s left: no countdown yet
        await _sut.OnClockTickAsync();
        _soundEffects.Verify(player => player.Play(SoundEffect.TimerTick), Times.Never);

        _clock.Advance(TimeSpan.FromMilliseconds(19_500)); // 10.5 s left: second 10 begins
        await _sut.OnClockTickAsync();
        _clock.Advance(TimeSpan.FromMilliseconds(100)); // 10.4 s: same second
        await _sut.OnClockTickAsync();
        _clock.Advance(TimeSpan.FromMilliseconds(100)); // 10.3 s: same second
        await _sut.OnClockTickAsync();
        _soundEffects.Verify(player => player.Play(SoundEffect.TimerTick), Times.Once);

        _clock.Advance(TimeSpan.FromMilliseconds(400)); // 9.9 s: second 9 begins
        await _sut.OnClockTickAsync();
        _soundEffects.Verify(player => player.Play(SoundEffect.TimerTick), Times.Exactly(2));

        _clock.Advance(TimeSpan.FromMilliseconds(5_000)); // 4.9 s: second 4 begins, warning zone
        await _sut.OnClockTickAsync();
        _clock.Advance(TimeSpan.FromMilliseconds(100)); // 4.8 s: same second
        await _sut.OnClockTickAsync();

        _soundEffects.Verify(player => player.Play(SoundEffect.TimerWarning), Times.Once);
        _soundEffects.Verify(player => player.Play(SoundEffect.TimerTick), Times.Exactly(2));
    }

    [Fact]
    public async Task OnClockTick_WhenTimeRunsOut_EndsRoundAndShowsResults()
    {
        var results = new RoundResultsViewModel(_navigation.Object, _session, new FakeClipboard(), NullLogger<RoundResultsViewModel>.Instance);
        _navigation.Setup(n => n.CurrentViewModel).Returns(results);
        _clock.Advance(TimeSpan.FromSeconds(181));

        await _sut.OnClockTickAsync();

        _sut.TimeRemaining.Should().Be(TimeSpan.Zero);
        _gameEngine.Verify(g => g.EndRound(), Times.Once);
        _navigation.Verify(n => n.NavigateTo<RoundResultsViewModel>(), Times.Once);
        _sut.IsClockRunning.Should().BeFalse();
    }

    [Fact]
    public async Task OnClockTick_BeforeTimeRunsOut_DoesNotEndRound()
    {
        _clock.Advance(TimeSpan.FromMilliseconds(179_900));

        await _sut.OnClockTickAsync();

        _gameEngine.Verify(g => g.EndRound(), Times.Never);
        _sut.IsClockRunning.Should().BeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EndOfRound_PassesHighScoreQualificationToResults(bool qualifies)
    {
        // The entry returned by TryRecordScoreAsync decides the banner.
        HighScoreEntry? entry = qualifies ? new HighScoreEntry { Score = 42 } : null;
        _highScoreService.Setup(h => h.TryRecordScoreAsync(_round)).ReturnsAsync(entry);
        var results = new RoundResultsViewModel(_navigation.Object, _session, new FakeClipboard(), NullLogger<RoundResultsViewModel>.Instance);
        _navigation.Setup(n => n.CurrentViewModel).Returns(results);
        _clock.Advance(TimeSpan.FromMinutes(3));

        await _sut.OnClockTickAsync();

        results.IsNewHighScore.Should().Be(qualifies);
    }

    [Theory]
    [InlineData(7, true)]
    [InlineData(3, false)]
    public async Task EndOfRound_OpensTheTrophyStage_OnlyWhenTheRecordLeadsItsTable(int leaderId, bool trophy)
    {
        // First place in its table, not a top-50 entry, is a big moment.
        var entry = new HighScoreEntry { Id = 7, Score = 420 };
        _highScoreService.Setup(h => h.TryRecordScoreAsync(_round)).ReturnsAsync(entry);
        _highScoreService.Setup(h => h.GetTopScoresAsync(It.IsAny<HighScoreTable>(), 1)).ReturnsAsync([new HighScoreEntry { Id = leaderId, Score = 500 }]);
        var results = new RoundResultsViewModel(_navigation.Object, _session, new FakeClipboard(), NullLogger<RoundResultsViewModel>.Instance);
        _navigation.Setup(n => n.CurrentViewModel).Returns(results);
        _clock.Advance(TimeSpan.FromMinutes(3));

        await _sut.OnClockTickAsync();

        results.IsNewHighScore.Should().BeTrue();
        results.IsTrophyStage.Should().Be(trophy);
    }

    [Theory]
    [InlineData(500, true)]
    [InlineData(420, false)]
    public async Task EndOfRound_OnTheRealHighScoreTables_OpensTheTrophyStage_ForFirstPlace_AndNotForATieWithTheLeader(int score, bool trophy)
    {
        // On the real service and its SQLite tables, with no id faked: a ranked round that takes first place
        // in its table opens the trophy stage, and one that ties the leader enters the top 50 behind it.
        var highScores = new HighScoreService(new HighScoreTableRepository(await CreateHighScoreRepositoryAsync()), NullLogger<HighScoreService>.Instance);
        GameSetup tournament = GameSetup.Tournament(GameMode.Standard);
        (await highScores.TryRecordScoreAsync(ScoredRound(new GameRound(CreateTestBoard(), tournament, _clock), 420))).Should().NotBeNull();
        GameRound round = ScoredRound(new GameRound(CreateTestBoard(), tournament, _clock), score);
        var engine = new Mock<IGameEngine>();
        engine.Setup(g => g.StartRound(It.IsAny<GameSetup>())).Returns(round);
        engine.Setup(g => g.EndRound()).Returns(() =>
        {
            round.State = GameRoundState.Ended;
            return round;
        });
        GameViewModel vm = CreateViewModel(engine.Object, new FakeGameSession(tournament), highScoreService: highScores);
        var results = new RoundResultsViewModel(_navigation.Object, _session, new FakeClipboard(), NullLogger<RoundResultsViewModel>.Instance);
        _navigation.Setup(n => n.CurrentViewModel).Returns(results);
        _clock.Advance(TimeSpan.FromMinutes(3));

        await vm.OnClockTickAsync();

        results.IsNewHighScore.Should().BeTrue("both scores enter the table's top 50");
        results.IsTrophyStage.Should().Be(trophy, trophy ? "first place in its table opens the trophy stage" : "a tie leaves the leader's earlier score in first place");
    }

    [Theory]
    [InlineData(GameMode.Standard, "Standard")]
    [InlineData(GameMode.BigBoard, "Big Board")]
    [InlineData(GameMode.SuperBoard, "Super Board")]
    public void ModeName_ShowsReadableNameOfRoundMode(GameMode mode, string expected)
    {
        var engine = new Mock<IGameEngine>();
        engine.Setup(g => g.StartRound(GameSetup.Tournament(mode)))
            .Returns(new GameRound(CreateTestBoard(), GameSetup.Tournament(mode), _clock));

        GameViewModel vm = CreateViewModel(engine.Object, new FakeGameSession(GameSetup.Tournament(mode)));

        vm.ModeName.Should().Be(expected);
    }

    [Fact]
    public async Task TimeProgress_FallsFromOneToZeroAsTimeRunsDown()
    {
        // 45 s into a 180 s round => 135/180 = 0.75 left.
        _sut.TimeProgress.Should().Be(1.0);
        var changed = new List<string?>();
        _sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        _clock.Advance(TimeSpan.FromSeconds(45));
        await _sut.OnClockTickAsync();

        _sut.TimeProgress.Should().BeApproximately(0.75, 1e-9);
        changed.Should().Contain(nameof(GameViewModel.TimeProgress));

        _clock.Advance(TimeSpan.FromSeconds(135));
        await _sut.OnClockTickAsync();

        _sut.TimeProgress.Should().Be(0.0);
    }

    [Fact]
    public async Task TimeProgress_WithoutARound_IsZero()
    {
        var engine = new Mock<IGameEngine>();
        engine.Setup(g => g.StartRound(It.IsAny<GameSetup>())).Throws(new InvalidOperationException("no board"));

        GameViewModel vm = CreateViewModel(engine.Object, _session);
        await vm.Initialization;

        vm.TimeProgress.Should().Be(0.0);
        vm.Tiles.Should().BeEmpty();
    }

    [Fact]
    public void Dispose_StopsTheClock()
    {
        // A disposed game screen never keeps a round clock running.
        _sut.Dispose();

        _sut.IsClockRunning.Should().BeFalse();
    }

    public void Dispose()
    {
        _sut.Dispose();
        foreach (GameViewModel vm in _extraViewModels)
        {
            vm.Dispose();
        }

        foreach (BafflewordDatabase database in _databases)
        {
            database.Dispose();
        }

        SqliteConnection.ClearAllPools();
        try
        {
            if (Directory.Exists(_databaseDirectory))
            {
                Directory.Delete(_databaseDirectory, recursive: true);
            }
        }
        catch (IOException)
        {
            // Best effort: a leftover temp directory does not affect any result.
        }
    }

    private static GameRound ScoredRound(GameRound round, int score)
    {
        round.AddWordResult(new WordResult("STRAINER", WordStatus.Valid, score));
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

    private GameViewModel CreateViewModel(IGameEngine engine, IGameSession session, INavigationService? navigation = null, IHighScoreService? highScoreService = null)
    {
        GameViewModel vm = CreateViewModelCore(engine, session, navigation, highScoreService);
        _extraViewModels.Add(vm);
        return vm;
    }

    private GameViewModel CreateViewModelCore(IGameEngine engine, IGameSession session, INavigationService? navigation = null, IHighScoreService? highScoreService = null)
    {
        return new GameViewModel(
            engine,
            navigation ?? _navigation.Object,
            _achievementService.Object,
            _achievementRepository.Object,
            highScoreService ?? _highScoreService.Object,
            _statisticsService.Object,
            _audioManager.Object,
            session,
            _toastService.Object,
            _effects,
            StubDaily.Create(),
            NullLogger<GameViewModel>.Instance,
            errors: _errors);
    }

    // The high-score tables on a SQLite database of their own, as the game opens them.
    private async Task<HighScoreRepository> CreateHighScoreRepositoryAsync()
    {
        Directory.CreateDirectory(_databaseDirectory);
        string connectionString = new SqliteConnectionStringBuilder { DataSource = Path.Combine(_databaseDirectory, $"baffleword-{_databases.Count}.db"), Pooling = false }.ToString();
        var database = new BafflewordDatabase(connectionString, NullLogger<BafflewordDatabase>.Instance);
        _databases.Add(database);
        await database.InitializeAsync();
        return new HighScoreRepository(database, NullLogger<HighScoreRepository>.Instance);
    }

    /// <summary>
    /// A UI context stand-in: work posted to it waits until <see cref="RunQueued"/>, as it would wait for the
    /// dispatcher.
    /// </summary>
    private sealed class QueuedSynchronizationContext : SynchronizationContext
    {
        private readonly Queue<(SendOrPostCallback Callback, object? State)> _queue = new();

        public override void Post(SendOrPostCallback d, object? state) => _queue.Enqueue((d, state));

        public T Run<T>(Func<T> action)
        {
            SynchronizationContext? previous = Current;
            SetSynchronizationContext(this);
            try
            {
                return action();
            }
            finally
            {
                SetSynchronizationContext(previous);
            }
        }

        public void RunQueued()
        {
            SynchronizationContext? previous = Current;
            SetSynchronizationContext(this);
            try
            {
                while (_queue.TryDequeue(out (SendOrPostCallback Callback, object? State) work))
                {
                    work.Callback(work.State);
                }
            }
            finally
            {
                SetSynchronizationContext(previous);
            }
        }
    }
}
