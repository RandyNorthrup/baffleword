// <copyright file="GameViewModelDailyTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.Tests.Navigation;
using Baffleword.App.ViewModels;
using Baffleword.Audio;
using Baffleword.Core.Daily;
using Baffleword.Core.Hints;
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
/// The game screen playing a Daily, over the real Daily records on SQLite: the attempt is spent before the board shows,
/// a played Daily never starts again (quit, restart or not), the score is saved as words are found, quitting or
/// closing keeps it, and a Daily played to the end is recorded with the streak and its share text. Practice and board
/// codes never touch the Daily records.
/// </summary>
public sealed class GameViewModelDailyTests : IAsyncLifetime
{
    // S T A R / E N I L / T O P S / D Qu E R
    private static readonly string[][] _letters =
    [
        ["S", "T", "A", "R"],
        ["E", "N", "I", "L"],
        ["T", "O", "P", "S"],
        ["D", "Qu", "E", "R"],
    ];

    private static readonly string[] _boardWords = ["RAIL", "SPOT", "STAR", "TONE", "QUOTE", "STAIN"];
    private static readonly int[][] _star = [[0, 0], [0, 1], [0, 2], [0, 3]];
    private static readonly int[][] _stain = [[0, 0], [0, 1], [0, 2], [1, 2], [1, 1]];
    private static readonly DateOnly _today = new(2026, 10, 20);

    private readonly Mock<INavigationService> _navigation = new();
    private readonly ErrorBannerViewModel _errors = new();
    private readonly Mock<IAchievementService> _achievements = new();
    private readonly Mock<IHighScoreService> _highScores = new();
    private readonly Mock<IStatisticsService> _statistics = new();
    private readonly Mock<IAudioManager> _audio = new();
    private readonly Mock<ISoundEffectPlayer> _sounds = new();
    private readonly List<GameViewModel> _created = [];
    private readonly List<Mock<IGameEngine>> _engines = [];
    private DailyStore _store = null!;

    public async ValueTask InitializeAsync()
    {
        _store = await DailyStore.OpenAsync(new DateTimeOffset(2026, 10, 20, 18, 0, 0, TimeSpan.Zero));
        _audio.Setup(a => a.SoundEffects).Returns(_sounds.Object);
        _statistics.Setup(s => s.GetStatisticsAsync()).ReturnsAsync(new GameStatistics());
        _achievements.Setup(a => a.CheckAchievements(It.IsAny<GameRound>(), It.IsAny<GameStatistics>())).Returns([]);
        _achievements.Setup(a => a.RecordBest(It.IsAny<string>(), It.IsAny<long>())).Returns([]);
    }

    public ValueTask DisposeAsync()
    {
        foreach (GameViewModel vm in _created)
        {
            vm.Dispose();
        }

        _store.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task ADaily_SpendsItsAttempt_BeforeItsBoardShows()
    {
        GameViewModel sut = await StartAsync(GameSetup.Daily(GameMode.Standard, _today));

        _engines[^1].Verify(e => e.StartRound(GameSetup.Daily(GameMode.Standard, _today)), Times.Once);
        sut.Tiles.Should().HaveCount(16);
        sut.IsDaily.Should().BeTrue("the pause menu warns that quitting uses the try");
        sut.StyleName.Should().Be("Daily");
        sut.HintsEnabled.Should().BeFalse("hints never appear in Daily");
        DailyResult spent = await StoredAsync(GameMode.Standard);
        spent.Outcome.Should().Be(DailyOutcome.Started);
        spent.TotalWords.Should().Be(6, "the board's word count is saved as soon as the round starts");
    }

    /// <summary>
    /// A Daily waits on Ready? with its board hidden and its try unspent; the press spends the try and
    /// starts the clock.
    /// </summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task ADaily_WaitsOnReady_WithItsTryUnspent_AndItsClockStartsOnThePress()
    {
        GameViewModel sut = await StartAsync(GameSetup.Daily(GameMode.Standard, _today), ready: false);

        sut.IsAwaitingReady.Should().BeTrue();
        sut.ReadyText.Should().Be("Today's Standard Daily: one try, under Tournament rules. The clock starts when you press Start.");
        sut.Tiles.Should().BeEmpty("the board stays hidden until Start");
        sut.IsClockRunning.Should().BeFalse();
        _engines[^1].Verify(e => e.StartRound(It.IsAny<GameSetup>()), Times.Never);
        (await _store.Service.GetDayAsync(_today)).ResultFor(GameMode.Standard).Should().BeNull("the try isn't spent before Start");

        sut.ReadyCommand.Execute(null);
        await sut.Initialization;
        await sut.StartFromReadyAsync();

        sut.IsAwaitingReady.Should().BeFalse();
        _engines[^1].Verify(e => e.StartRound(GameSetup.Daily(GameMode.Standard, _today)), Times.Once);
        sut.Tiles.Should().HaveCount(16);
        sut.IsClockRunning.Should().BeTrue("the clock starts on the press");
        (await StoredAsync(GameMode.Standard)).Outcome.Should().Be(DailyOutcome.Started);
    }

    /// <summary>
    /// Leaving the Ready? screen (Escape or Back) goes back to the Play hub without spending the try.
    /// </summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task LeavingReady_GoesBackToThePlayHub_WithoutSpendingTheTry()
    {
        GameViewModel sut = await StartAsync(GameSetup.Daily(GameMode.BigBoard, _today), ready: false);

        sut.HandleEscape().Should().BeTrue();
        for (int wait = 0; wait < 200 && !_navigation.Invocations.Any(call => call.Method.Name == nameof(INavigationService.NavigateTo)); wait++)
        {
            // The screen leaves once the navigation that opened it has finished, so the way back is queued.
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        _navigation.Verify(n => n.NavigateTo<PlayViewModel>(), Times.Once);
        (await _store.Service.GetDayAsync(_today)).ResultFor(GameMode.BigBoard).Should().BeNull();
        _engines[^1].Verify(e => e.StartRound(It.IsAny<GameSetup>()), Times.Never);
    }

    [Fact]
    public async Task APlayedDaily_NeverStartsAgain_EvenAfterARestart_AndTheScreenGoesBackToThePlayHub()
    {
        await StartAsync(GameSetup.Daily(GameMode.BigBoard, _today));

        GameViewModel again = await StartAsync(GameSetup.Daily(GameMode.BigBoard, _today));
        GameViewModel afterRestart = await StartAsync(GameSetup.Daily(GameMode.BigBoard, _today), await _store.RestartAsync());

        _engines[1].Verify(e => e.StartRound(It.IsAny<GameSetup>()), Times.Never);
        _engines[2].Verify(e => e.StartRound(It.IsAny<GameSetup>()), Times.Never);
        again.Tiles.Should().BeEmpty();
        afterRestart.Tiles.Should().BeEmpty();
        _navigation.Verify(n => n.NavigateTo<PlayViewModel>(), Times.Exactly(2));
        _errors.Message.Should().Be("You've already played today's Big Board Daily.", "the Play hub says why the Daily didn't start");
        _errors.IsShown.Should().BeTrue();
    }

    [Fact]
    public async Task TheScore_IsSaved_AsEachWordIsFound()
    {
        GameViewModel sut = await StartAsync(GameSetup.Daily(GameMode.Standard, _today));

        Trace(sut, _star);
        Trace(sut, _stain);

        DailyResult saved = await StoredAsync(GameMode.Standard);
        saved.Outcome.Should().Be(DailyOutcome.Started);
        saved.Score.Should().Be(2);
        saved.WordsFound.Should().Be(2);
        saved.LongestWord.Should().Be("STAIN");
    }

    // The Daily's one try never runs out while the player is away from the window.
    [Fact]
    public async Task LosingTheWindow_PausesTheDaily_UntilResume_WithoutSpendingIt()
    {
        GameViewModel sut = await StartAsync(GameSetup.Daily(GameMode.Standard, _today));

        TimeSpan before = sut.TimeRemaining;

        sut.PauseWhenInactive().Should().BeTrue();
        _store.Clock.Advance(TimeSpan.FromMinutes(2));
        await sut.OnClockTickAsync();

        sut.IsPaused.Should().BeTrue();
        sut.IsOverlayOpen.Should().BeTrue();
        sut.TimeRemaining.Should().Be(before, "the clock doesn't run while the player is away");
        (await StoredAsync(GameMode.Standard)).Outcome.Should().Be(DailyOutcome.Started, "the try is still in progress, not spent");
        _navigation.Verify(n => n.NavigateTo<MainMenuViewModel>(), Times.Never);
        sut.ResumeCommand.Execute(null);
        sut.IsPaused.Should().BeFalse();
        sut.TimeRemaining.Should().Be(before);
    }

    [Fact]
    public async Task QuittingADaily_KeepsTheScoreSoFar_DoesNotMoveTheStreak_AndUsesTheTry()
    {
        GameViewModel sut = await StartAsync(GameSetup.Daily(GameMode.Standard, _today));
        Trace(sut, _star);
        sut.PauseCommand.Execute(null);

        sut.QuitCommand.Execute(null);

        DailyResult quit = await StoredAsync(GameMode.Standard);
        quit.Outcome.Should().Be(DailyOutcome.Quit);
        quit.Score.Should().Be(1);
        quit.FinishedAtUtc.Should().NotBeNull();
        (await _store.Service.GetDayAsync(_today)).Streak.Should().Be(DailyStreak.None);
        _navigation.Verify(n => n.NavigateTo<MainMenuViewModel>(), Times.Once);

        GameViewModel retry = await StartAsync(GameSetup.Daily(GameMode.Standard, _today));
        retry.Tiles.Should().BeEmpty("quitting and starting again never retries a Daily");
    }

    [Fact]
    public async Task ClosingTheGameInTheMiddleOfADaily_CountsAsQuitting()
    {
        GameViewModel sut = await StartAsync(GameSetup.Daily(GameMode.SuperBoard, _today));
        Trace(sut, _star);

        sut.Dispose();

        DailyResult closed = await StoredAsync(GameMode.SuperBoard);
        closed.Outcome.Should().Be(DailyOutcome.Quit);
        closed.Score.Should().Be(1);
    }

    /// <summary>
    /// Replaying the tutorial from Settings opened over a paused Daily leaves the Daily, and leaving it
    /// quits it, as closing the game does: the try is recorded Quit with its score, not left Started for good.
    /// </summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task ReplayingTheTutorial_FromSettingsOverAPausedDaily_QuitsTheDaily()
    {
        using var screens = new SettingsOverAGame();
        GameViewModel sut = await StartAsync(GameSetup.Daily(GameMode.Standard, _today), navigation: screens.Navigation);
        screens.Show(sut);
        Trace(sut, _star);
        sut.PauseCommand.Execute(null);
        sut.SettingsCommand.Execute(null);
        bool settingsOverTheDaily = screens.Navigation.CurrentViewModel is SettingsViewModel;

        screens.ReplayTutorial();

        settingsOverTheDaily.Should().BeTrue("control: Settings opened over the paused Daily");
        screens.Navigation.CurrentViewModel.Should().BeOfType<TutorialViewModel>();
        DailyResult quit = await StoredAsync(GameMode.Standard);
        (quit.Outcome, quit.Score).Should().Be((DailyOutcome.Quit, 1));
    }

    /// <summary>
    /// The window losing the focus while a Daily's try is being spent (after Start, before its round
    /// plays) is remembered: the round starts paused, and its clock doesn't run while the player is away.
    /// </summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task LosingTheWindowWhileTheTryIsSpent_StartsTheDailyPaused()
    {
        var daily = new GatedDaily(_store.Service);
        GameViewModel sut = await StartAsync(GameSetup.Daily(GameMode.Standard, _today), daily, ready: false);

        Task starting = sut.StartFromReadyAsync();
        sut.PauseWhenInactive();
        daily.Open();
        await starting;
        TimeSpan before = sut.TimeRemaining;
        _store.Clock.Advance(TimeSpan.FromMinutes(1));
        await sut.OnClockTickAsync();

        sut.Tiles.Should().HaveCount(16, "control: the round started");
        (sut.IsPaused, sut.TimeRemaining).Should().Be((true, before), "the round starts paused, its clock waiting for Resume");
    }

    /// <summary>
    /// The window coming back while the try is still being spent drops the pause it asked for, so
    /// the Daily starts playing in front of the player; leaving again asks for it again.
    /// </summary>
    /// <param name="leftAgain">Whether the player left the window again before the round started.</param>
    /// <returns>A task.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ComingBackWhileTheTryIsSpent_StartsTheDailyPlaying_UnlessThePlayerLeftAgain(bool leftAgain)
    {
        var daily = new GatedDaily(_store.Service);
        GameViewModel sut = await StartAsync(GameSetup.Daily(GameMode.Standard, _today), daily, ready: false);
        IPausesWhenInactive window = sut;

        Task starting = sut.StartFromReadyAsync();
        window.PauseWhenInactive();
        window.WindowActivated();
        if (leftAgain)
        {
            window.PauseWhenInactive();
        }

        daily.Open();
        await starting;

        sut.Tiles.Should().HaveCount(16, "control: the round started");
        sut.IsPaused.Should().Be(leftAgain, leftAgain ? "the player left again before the round started" : "the player came back before the round started");
    }

    [Fact]
    public async Task ADailyPlayedToTheEnd_IsRecorded_MovesTheStreak_AndItsResultsOfferShare()
    {
        var results = new RoundResultsViewModel(_navigation.Object, new FakeGameSession(), new FakeClipboard(), NullLogger<RoundResultsViewModel>.Instance);
        _navigation.Setup(n => n.CurrentViewModel).Returns(results);
        GameViewModel sut = await StartAsync(GameSetup.Daily(GameMode.Standard, _today));
        Trace(sut, _star);
        Trace(sut, _stain);

        _store.Clock.Advance(TimeSpan.FromMinutes(3));
        await sut.OnClockTickAsync();

        DailyResult completed = await StoredAsync(GameMode.Standard);
        completed.Outcome.Should().Be(DailyOutcome.Completed);
        completed.Score.Should().Be(2);
        (await _store.Service.GetDayAsync(_today)).Streak.Should().Be(new DailyStreak(1, 1, _today));
        _achievements.Verify(a => a.RecordBest(DailyStreak.BestStreakCounter, 1), Times.Once, "the best streak feeds On a Roll");
        _achievements.Verify(a => a.CheckAchievements(It.IsAny<GameRound>(), It.Is<GameStatistics>(s => s.RankedRoundsPlayed == 1)), Times.Once, "a Daily is ranked");
        _highScores.Verify(h => h.TryRecordScoreAsync(It.IsAny<GameRound>()), Times.Never, "a Daily never reaches a high-score table");
        _statistics.Verify(s => s.UpdateStatisticsAsync(It.Is<GameRound>(r => r.Setup.Style == PlayStyle.Daily)), Times.Once);
        _sounds.Verify(s => s.Play(SoundEffect.RoundEnd), Times.Once, "the timer ran out");
        results.IsDaily.Should().BeTrue();
        results.IsDailyComplete.Should().BeTrue();
        results.StreakText.Should().Be("1-day streak");
        results.ShareText.Should().Be(DailyShareText.Build(completed, 1));
        results.NewRoundCommand.CanExecute(null).Should().BeFalse("a Daily has one try");
        results.PracticeCommand.CanExecute(null).Should().BeTrue();
    }

    [Fact]
    public async Task APracticeAndABoardCode_NeverTouchTheDailyRecords()
    {
        var results = new RoundResultsViewModel(_navigation.Object, new FakeGameSession(), new FakeClipboard(), NullLogger<RoundResultsViewModel>.Instance);
        _navigation.Setup(n => n.CurrentViewModel).Returns(results);
        BoardSeed seed = DailySeed.For(_today, GameMode.Standard);

        GameViewModel practice = await StartAsync(GameSetup.Practice(GameMode.Standard, seed));
        practice.StyleName.Should().Be("Practice");
        practice.IsDaily.Should().BeFalse();
        Trace(practice, _star);
        _store.Clock.Advance(TimeSpan.FromMinutes(3));
        await practice.OnClockTickAsync();

        GameViewModel coded = await StartAsync(GameSetup.Tournament(GameMode.Standard, seed));
        coded.StyleName.Should().Be("Seeded");
        coded.QuitCommand.Execute(null);

        (await _store.Service.GetDayAsync(_today)).Results.Should().BeEmpty("neither spends or records a Daily");
        (await _store.Service.GetDayAsync(_today)).Streak.Should().Be(DailyStreak.None);
        _achievements.Verify(a => a.RecordBest(It.IsAny<string>(), It.IsAny<long>()), Times.Never);
        _highScores.Verify(h => h.TryRecordScoreAsync(It.IsAny<GameRound>()), Times.Never, "Practice is unranked");
        (await _store.Service.TryBeginAsync(GameSetup.Daily(GameMode.Standard, _today))).Should().BeTrue("replaying the board never spends the Daily");
    }

    private static GameBoard Board() =>
        new([.. _letters.Select((row, r) => row.Select((letter, c) => new BoardCell(letter, r, c)).ToArray())]);

    private static void Trace(GameViewModel vm, int[][] path)
    {
        TileViewModel TileAt(int[] cell) => vm.Tiles.Single(t => t.Row == cell[0] && t.Column == cell[1]);
        vm.BeginDragSelection(TileAt(path[0]));
        foreach (int[] cell in path.Skip(1))
        {
            vm.ExtendDragSelection(TileAt(cell));
        }

        vm.EndDragSelection();
    }

    private async Task<DailyResult> StoredAsync(GameMode board)
    {
        await _store.Service.FlushAsync();
        return (await _store.Service.GetDayAsync(_today)).ResultFor(board)!;
    }

    private async Task<GameViewModel> StartAsync(GameSetup setup, IDailyService? daily = null, bool ready = true, INavigationService? navigation = null)
    {
        GameRound? round = null;
        var engine = new Mock<IGameEngine>();
        engine.Setup(e => e.StartRound(It.IsAny<GameSetup>())).Returns((GameSetup s) =>
        {
            round = new GameRound(Board(), s, _store.Clock) { BoardSeed = s.BoardSeed ?? new BoardSeed(1UL) };
            if (GameEngine.SolvesAtStart(s))
            {
                round.AllPossibleWords = _boardWords;
                round.TotalPossibleWords = _boardWords.Length;
            }

            return round;
        });
        engine.Setup(e => e.SubmitWord(It.IsAny<string>())).Returns((string word) =>
        {
            string upper = word.ToUpperInvariant();
            WordStatus status = _boardWords.Contains(upper) ? WordStatus.Valid : WordStatus.NotInDictionary;
            var result = new WordResult(upper, status, status == WordStatus.Valid ? 1 : 0);
            round!.AddWordResult(result);
            return result;
        });
        engine.Setup(e => e.PauseRound()).Callback(() => round!.State = GameRoundState.Paused);
        engine.Setup(e => e.ResumeRound()).Callback(() => round!.State = GameRoundState.Playing);
        engine.Setup(e => e.EndRound()).Returns(() =>
        {
            round!.State = GameRoundState.Ended;
            round.AllPossibleWords ??= _boardWords;
            round.TotalPossibleWords = _boardWords.Length;
            return round;
        });
        _engines.Add(engine);

        var vm = new GameViewModel(
            engine.Object,
            navigation ?? _navigation.Object,
            _achievements.Object,
            new Mock<IAchievementRepository>().Object,
            _highScores.Object,
            _statistics.Object,
            _audio.Object,
            new FakeGameSession(setup),
            new Mock<IToastService>().Object,
            NullFxService.Instance,
            daily ?? _store.Service,
            NullLogger<GameViewModel>.Instance,
            new HintService(),
            _errors);
        _created.Add(vm);
        await vm.Initialization;
        if (ready && vm.IsAwaitingReady)
        {
            await vm.StartFromReadyAsync();
        }

        return vm;
    }

    // The Daily records on SQLite, with spending a try held until the test opens it.
    private sealed class GatedDaily(IDailyService inner) : IDailyService
    {
        private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public IReadOnlyList<GameMode> Boards => inner.Boards;

        public DateOnly Today => inner.Today;

        public TimeSpan TimeUntilNextDaily => inner.TimeUntilNextDaily;

        public void Open() => _gate.SetResult();

        public Task<DailyDay> GetDayAsync(DateOnly day) => inner.GetDayAsync(day);

        public async Task<bool> TryBeginAsync(GameSetup setup)
        {
            await _gate.Task.ConfigureAwait(false);
            return await inner.TryBeginAsync(setup).ConfigureAwait(false);
        }

        public void SaveProgress(GameRound round) => inner.SaveProgress(round);

        public Task<DailyCompletion> CompleteAsync(GameRound round) => inner.CompleteAsync(round);

        public Task QuitAsync(GameRound round) => inner.QuitAsync(round);

        public Task<IReadOnlyList<DailyResult>> GetTopAsync(GameMode board, int count) => inner.GetTopAsync(board, count);

        public Task FlushAsync() => inner.FlushAsync();
    }
}
