// <copyright file="GameViewModelModesTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.Audio;
using Baffleword.Core.Hints;
using Baffleword.Core.Models;
using Baffleword.Core.Repositories;
using Baffleword.Core.Services;
using Baffleword.Core.Setup;
using Baffleword.Fx;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// The game screen in the M3 play styles: untimed rounds and Finish, the Casual words-left panel, hints, rotation, and
/// unranked rounds never reaching a high-score table.
/// </summary>
public sealed class GameViewModelModesTests : IDisposable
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

    // Tile paths (row, column) of some of the board's words.
    private static readonly int[][] _star = [[0, 0], [0, 1], [0, 2], [0, 3]];
    private static readonly int[][] _rail = [[0, 3], [0, 2], [1, 2], [1, 3]];
    private static readonly int[][] _spot = [[2, 3], [2, 2], [2, 1], [2, 0]];
    private static readonly int[][] _tone = [[2, 0], [2, 1], [1, 1], [1, 0]];
    private static readonly int[][] _quote = [[3, 1], [2, 1], [2, 0], [1, 0]];
    private static readonly int[][] _stain = [[0, 0], [0, 1], [0, 2], [1, 2], [1, 1]];

    private readonly Mock<INavigationService> _navigation = new();
    private readonly Mock<IAchievementService> _achievements = new();
    private readonly Mock<IHighScoreService> _highScores = new();
    private readonly Mock<IStatisticsService> _statistics = new();
    private readonly Mock<IAudioManager> _audio = new();
    private readonly Mock<ISoundEffectPlayer> _sounds = new();
    private readonly RecordingFxService _effects = new();
    private readonly ManualTimeProvider _clock = new();
    private readonly List<GameViewModel> _created = [];
    private Mock<IGameEngine> _engine = new();
    private GameRound? _round;

    public GameViewModelModesTests()
    {
        _audio.Setup(a => a.SoundEffects).Returns(_sounds.Object);
        _statistics.Setup(s => s.GetStatisticsAsync()).ReturnsAsync(new GameStatistics());
        _achievements.Setup(a => a.CheckAchievements(It.IsAny<GameRound>(), It.IsAny<GameStatistics>())).Returns([]);
        _effects.SetBoardLayout(FxBoardLayout.Grid(0, 0, 4, 4, 56, 6));
    }

    public static TheoryData<string> TimedSetups => ["Tournament", "TimedCustom"];

    public static TheoryData<string> UntimedSetups => ["Casual", "UntimedCustom"];

    [Fact]
    public void AnUntimedRound_HidesTheTimer_AndOffersFinish()
    {
        GameViewModel sut = Start(GameSetup.Casual(GameMode.Standard));

        sut.IsTimed.Should().BeFalse();
        sut.IsUntimed.Should().BeTrue();
        sut.TimeProgress.Should().Be(0.0);
        sut.IsTimerWarning.Should().BeFalse();
        sut.FinishCommand.CanExecute(null).Should().BeTrue();
        sut.FoundCountText.Should().Be("0 / 6");
        sut.StyleName.Should().Be("Casual");
    }

    [Fact]
    public void ATimedRound_KeepsItsTimer_AndHasNoFinish()
    {
        GameViewModel sut = Start(GameSetup.Tournament(GameMode.Standard));

        sut.IsTimed.Should().BeTrue();
        sut.TimeRemainingText.Should().Be("3:00");
        sut.FinishCommand.CanExecute(null).Should().BeFalse("Tournament keeps its official timer: no early finish");
        sut.ShowsWordsLeft.Should().BeFalse();
        sut.HintsEnabled.Should().BeFalse("Tournament never has hints");
        sut.HintCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task AnUntimedRound_NeverTimesOut_HoweverLongItIsPlayed()
    {
        GameViewModel sut = Start(GameSetup.Casual(GameMode.Standard));

        for (int tick = 0; tick < 5; tick++)
        {
            _clock.Advance(TimeSpan.FromHours(2));
            await sut.OnClockTickAsync();
        }

        _engine.Verify(e => e.EndRound(), Times.Never);
        sut.IsClockRunning.Should().BeTrue();
        _sounds.Verify(s => s.Play(SoundEffect.TimerTick), Times.Never);
        _sounds.Verify(s => s.Play(SoundEffect.TimerWarning), Times.Never);
    }

    [Fact]
    public async Task Finish_AsksFirst_HoldsTheRound_ThenEndsItAndShowsTheResults()
    {
        GameViewModel sut = Start(GameSetup.Casual(GameMode.Standard));
        Trace(sut, _star);
        var results = new RoundResultsViewModel(_navigation.Object, new FakeGameSession(), new FakeClipboard(), NullLogger<RoundResultsViewModel>.Instance);
        _navigation.Setup(n => n.CurrentViewModel).Returns(results);

        sut.FinishCommand.Execute(null);

        sut.IsConfirmingFinish.Should().BeTrue();
        sut.IsOverlayOpen.Should().BeTrue();
        sut.FinishPromptText.Should().StartWith("You've found 1 of 6 words.");
        _engine.Verify(e => e.PauseRound(), Times.Once);
        sut.IsClockRunning.Should().BeFalse("the round is held while the player decides");
        sut.RotateCommand.CanExecute(null).Should().BeFalse();
        sut.HintCommand.CanExecute(null).Should().BeFalse();
        _sounds.Verify(s => s.Play(SoundEffect.Pause), Times.Once);

        sut.ConfirmFinishCommand.Execute(null);
        await WaitFor(() => results.WordsFound == 1);

        _engine.Verify(e => e.EndRound(), Times.Once);
        _sounds.Verify(s => s.Play(SoundEffect.FinishSting), Times.Once, "finishing has its own sting");
        _sounds.Verify(s => s.Play(SoundEffect.RoundEnd), Times.Never, "the finish sting replaces the round-end sound");
        _navigation.Verify(n => n.NavigateTo<RoundResultsViewModel>(), Times.Once);
        results.WordsFound.Should().Be(1);
    }

    [Fact]
    public void KeepPlaying_ClosesTheConfirmation_AndResumes()
    {
        GameViewModel sut = Start(GameSetup.Custom(GameMode.Standard, null, 3, hintsEnabled: false));
        sut.FinishCommand.Execute(null);

        sut.CancelFinishCommand.Execute(null);

        sut.IsConfirmingFinish.Should().BeFalse();
        _engine.Verify(e => e.ResumeRound(), Times.Once);
        sut.IsClockRunning.Should().BeTrue();
        _engine.Verify(e => e.EndRound(), Times.Never);
        _sounds.Verify(s => s.Play(SoundEffect.Resume), Times.Once);
    }

    [Fact]
    public void PauseStillWorks_InAnUntimedRound()
    {
        GameViewModel sut = Start(GameSetup.Casual(GameMode.Standard));

        sut.PauseCommand.Execute(null);

        sut.IsPaused.Should().BeTrue();
        _engine.Verify(e => e.PauseRound(), Times.Once);
        sut.FinishCommand.CanExecute(null).Should().BeFalse("finishing waits until the round is resumed");
        sut.ResumeCommand.Execute(null);
        sut.IsPaused.Should().BeFalse();
    }

    [Theory]
    [InlineData(PlayStyle.Casual)]
    [InlineData(PlayStyle.Custom)]
    public async Task AnUnrankedRound_NeverAsksForAHighScore_AndShowsNoBanner(PlayStyle style)
    {
        GameSetup setup = style == PlayStyle.Casual
            ? GameSetup.Casual(GameMode.Standard)
            : GameSetup.Custom(GameMode.Standard, TimeSpan.FromMinutes(1), 3, hintsEnabled: true);
        _highScores.Setup(h => h.TryRecordScoreAsync(It.IsAny<GameRound>())).ReturnsAsync(new HighScoreEntry { Score = 999 });
        var results = new RoundResultsViewModel(_navigation.Object, new FakeGameSession(), new FakeClipboard(), NullLogger<RoundResultsViewModel>.Instance);
        _navigation.Setup(n => n.CurrentViewModel).Returns(results);
        GameViewModel sut = Start(setup);
        Trace(sut, _star);

        if (setup.IsTimed)
        {
            _clock.Advance(TimeSpan.FromMinutes(1));
            await sut.OnClockTickAsync();
        }
        else
        {
            sut.FinishCommand.Execute(null);
            sut.ConfirmFinishCommand.Execute(null);
            await WaitFor(() => results.WordsFound == 1);
        }

        _highScores.Verify(h => h.TryRecordScoreAsync(It.IsAny<GameRound>()), Times.Never);
        results.IsNewHighScore.Should().BeFalse();
        _statistics.Verify(s => s.UpdateStatisticsAsync(It.IsAny<GameRound>()), Times.Once, "unranked rounds still feed lifetime statistics");
        _achievements.Verify(a => a.CheckAchievements(It.IsAny<GameRound>(), It.Is<GameStatistics>(st => st.TotalRoundsPlayed == 1 && st.RankedRoundsPlayed == 0)), Times.Once);
    }

    [Fact]
    public void WordsLeft_CountsTheBoardByLength_AndUpdatesLiveAsWordsAreFound()
    {
        GameViewModel sut = Start(GameSetup.Casual(GameMode.Standard));
        WordsLeftViewModel left = sut.WordsLeft!;

        left.Groups.Select(g => g.Text).Should().Equal("4 letters · 4 left", "5 letters · 2 left");
        Trace(sut, _star);
        Trace(sut, _rail);

        left.Groups.Select(g => g.Text).Should().Equal("4 letters · 2 left", "5 letters · 2 left");
        left.SummaryText.Should().Be("4 words left");
        left.FoundCount.Should().Be(2);
        sut.FoundCountText.Should().Be("2 / 6");
        _sounds.Verify(s => s.Play(SoundEffect.LengthComplete), Times.Never, "no length is complete yet");
    }

    [Fact]
    public void WordsLeft_CompletingALength_TicksIt()
    {
        GameViewModel sut = Start(GameSetup.Casual(GameMode.Standard));
        RemainingWordsGroupViewModel fives = sut.WordsLeft!.Groups.Single(g => g.Length == 5);
        var changed = new List<string?>();
        fives.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        Trace(sut, _quote);
        Trace(sut, _stain);

        fives.IsComplete.Should().BeTrue();
        fives.Text.Should().Be("5 letters · all 2");
        changed.Should().Contain(nameof(RemainingWordsGroupViewModel.IsComplete), "the view pops the tick in when the length completes");
        _sounds.Verify(s => s.Play(SoundEffect.LengthComplete), Times.Once, "a completed length gets its tick sound");
        _sounds.Verify(s => s.Play(SoundEffect.TimerTick), Times.Never, "the countdown tick is no longer borrowed for it");
    }

    [Fact]
    public async Task ClearingACasualBoard_CelebratesThenFinishesTheRoundByItself()
    {
        GameViewModel sut = Start(GameSetup.Casual(GameMode.Standard));
        foreach (int[][] word in new[] { _star, _rail, _spot, _tone, _quote })
        {
            Trace(sut, word);
        }

        _effects.Clear();
        Trace(sut, _stain);

        sut.WordsLeft!.IsBoardCleared.Should().BeTrue();
        sut.LastSubmissionFeedback.Should().StartWith("Board cleared!");
        _sounds.Verify(s => s.Play(SoundEffect.BoardCleared), Times.Once);
        _sounds.Verify(s => s.Play(SoundEffect.WordValidEpic), Times.Never, "the board-cleared fanfare replaces the long-word sting");
        _effects.CommandsOf<WordAcceptedCommand>().Should().Contain(c => c.Tiles.Length == 16, "the whole board bursts");
        _engine.Verify(e => e.EndRound(), Times.Never, "the celebration plays first");

        // The 2.8 s fanfare plays out (27 ticks of 100 ms) before the round ends on the 28th.
        for (int tick = 0; tick < 27; tick++)
        {
            await sut.OnClockTickAsync();
        }

        _engine.Verify(e => e.EndRound(), Times.Never, "nothing cuts the fanfare off");
        await sut.OnClockTickAsync();

        _engine.Verify(e => e.EndRound(), Times.Once);
        _sounds.Verify(s => s.Play(SoundEffect.RoundEnd), Times.Never, "the fanfare was the ending: no round-end sound after it");
        _sounds.Verify(s => s.Play(SoundEffect.FinishSting), Times.Never);
    }

    [Fact]
    public void Hint_EscalatesPerWord_WithTheFxPulseThenTheGhostTrail()
    {
        GameViewModel sut = Start(GameSetup.Casual(GameMode.Standard));

        sut.HintCommand.Execute(null);
        Hint first = sut.CurrentHint!;
        int start = Index(first.StartTile);

        first.Tier.Should().Be(HintTier.StartTile);
        _effects.CommandsOf<HintPulseCommand>().Should().ContainSingle().Which.Tile.Should().Be(_effects.BoardLayout.Tiles[start]);
        _effects.CommandsOf<HintTrailCommand>().Should().BeEmpty("the first hint only points at the start tile");
        sut.Tiles[start].IsHintStart.Should().BeTrue();
        sut.HintText.Should().Be("A word starts on the glowing tile");
        _sounds.Verify(s => s.Play(SoundEffect.HintChime, SoundPlayOptions.None), Times.Once, "the first tier rings the chime at its own pitch");

        sut.HintCommand.Execute(null);
        sut.CurrentHint!.Tier.Should().Be(HintTier.Opening);
        _effects.CommandsOf<HintTrailCommand>().Should().ContainSingle().Which.Points.Should().HaveCount(2, "the opening shows the first two tiles");
        sut.Tiles[Index(first.Path[1])].IsHintNext.Should().BeTrue();
        sut.HintText.Should().Contain(first.Length + " letters");
        _sounds.Verify(s => s.Play(SoundEffect.HintChime, new SoundPlayOptions(2f, 0f)), Times.Once, "the second tier rings a whole tone higher");

        sut.HintCommand.Execute(null);
        sut.CurrentHint!.Tier.Should().Be(HintTier.FullPath);
        _effects.CommandsOf<HintTrailCommand>()[^1].Points.Should().HaveCount(first.Path.Count, "the full path is revealed");
        _sounds.Verify(s => s.Play(SoundEffect.HintChime, new SoundPlayOptions(4f, 0f)), Times.Once, "the third tier rings two whole tones higher");
        _sounds.Verify(s => s.Play(SoundEffect.HintChime, It.IsAny<SoundPlayOptions>()), Times.Exactly(3));
        _sounds.Verify(s => s.Play(SoundEffect.TileClick), Times.Never, "the M3 stand-ins are gone");
        _sounds.Verify(s => s.Play(SoundEffect.ToastWhoosh), Times.Never);
        _engine.Verify(e => e.SubmitWord(It.IsAny<string>()), Times.Never, "a hint never enters the word");
        sut.HintsUsed.Should().Be(3);
        sut.HintsUsedText.Should().Be("3 used");
    }

    [Fact]
    public void FindingTheHintedWord_ClearsTheHint()
    {
        GameViewModel sut = Start(GameSetup.Casual(GameMode.Standard));
        sut.HintCommand.Execute(null);
        Hint hint = sut.CurrentHint!;

        Trace(sut, Paths()[hint.Word]);

        sut.CurrentHint.Should().BeNull();
        sut.HintText.Should().BeEmpty();
        sut.Tiles.Should().OnlyContain(tile => !tile.IsHintStart && !tile.IsHintNext);
        sut.HintCommand.Execute(null);
        sut.CurrentHint!.Word.Should().NotBe(hint.Word);
        sut.HintsUsed.Should().Be(2);
    }

    [Fact]
    public void ACustomRoundWithHintsOff_HasNoHintButton()
    {
        GameViewModel sut = Start(GameSetup.Custom(GameMode.Standard, TimeSpan.FromMinutes(3), 3, hintsEnabled: false));

        sut.HintsEnabled.Should().BeFalse();
        sut.HintCommand.CanExecute(null).Should().BeFalse();
        sut.HintCommand.Execute(null);
        sut.HintsUsed.Should().Be(0);
    }

    [Fact]
    public void Rotate_TurnsTheTilesShownPosition_ButNotTheirAdjacency_InTournamentToo()
    {
        GameViewModel sut = Start(GameSetup.Tournament(GameMode.Standard));
        TileViewModel topLeft = sut.Tiles[0];

        sut.RotateCommand.CanExecute(null).Should().BeTrue("rotating the tray is allowed in Tournament");
        sut.RotateCommand.Execute(null);

        sut.QuarterTurns.Should().Be(1);
        sut.RotationCount.Should().Be(1);
        _round!.Rotations.Should().Be(1);
        (topLeft.DisplayRow, topLeft.DisplayColumn).Should().Be((0, 3), "the top-left tile turns to the top-right corner");
        (topLeft.Row, topLeft.Column).Should().Be((0, 0), "its logical position never changes");
        _sounds.Verify(s => s.Play(SoundEffect.BoardTurn), Times.Once, "the board turn has its own sound");
        _sounds.Verify(s => s.Play(SoundEffect.ToastWhoosh), Times.Never);

        for (int i = 0; i < 3; i++)
        {
            sut.RotateCommand.Execute(null);
        }

        sut.QuarterTurns.Should().Be(0);
        sut.RotationCount.Should().Be(4);
        sut.Tiles.Should().OnlyContain(tile => tile.DisplayRow == tile.Row && tile.DisplayColumn == tile.Column, "four turns are a full turn");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void AfterRotating_SelectionStillFollowsLogicalAdjacency(int turns)
    {
        GameViewModel sut = Start(GameSetup.Tournament(GameMode.Standard));
        for (int i = 0; i < turns; i++)
        {
            sut.RotateCommand.Execute(null);
        }

        Trace(sut, _stain);

        _engine.Verify(e => e.SubmitWord("STAIN"), Times.Once, "the same tiles still spell the same word");
        sut.FoundWords.Should().ContainSingle(w => w.Word == "STAIN");
    }

    [Fact]
    public void AfterRotating_TilesThatDoNotTouchStillCannotBeChained()
    {
        GameViewModel sut = Start(GameSetup.Tournament(GameMode.Standard));
        sut.RotateCommand.Execute(null);

        // S (0,0) is now shown in the top-right corner and D (3,0) in the top-left: still three rows apart logically.
        sut.BeginDragSelection(sut.Tiles[0]);
        sut.ExtendDragSelection(sut.Tiles[12]);

        sut.CurrentWord.Should().Be("S");
        (sut.Tiles[12].DisplayRow, sut.Tiles[12].DisplayColumn).Should().Be((0, 0));
        sut.EndDragSelection();
    }

    [Fact]
    public void Rotate_DuringADrag_DropsTheSelection_AndCountsTheTurn()
    {
        GameViewModel sut = Start(GameSetup.Tournament(GameMode.Standard));
        sut.BeginDragSelection(sut.Tiles[0]);
        sut.ExtendDragSelection(sut.Tiles[1]);

        sut.RotateCommand.Execute(null);

        sut.IsDragging.Should().BeFalse();
        sut.CurrentWord.Should().BeEmpty();
        sut.Tiles.Should().OnlyContain(tile => !tile.IsSelected);
        _engine.Verify(e => e.SubmitWord(It.IsAny<string>()), Times.Never);
        _round!.Rotations.Should().Be(1);
    }

    [Fact]
    public void Rotate_IsUnavailableWhilePaused()
    {
        GameViewModel sut = Start(GameSetup.Tournament(GameMode.Standard));
        sut.PauseCommand.Execute(null);

        sut.RotateCommand.CanExecute(null).Should().BeFalse();
        sut.RotateCommand.Execute(null);
        _round!.Rotations.Should().Be(0);
    }

    public void Dispose()
    {
        foreach (GameViewModel vm in _created)
        {
            vm.Dispose();
        }
    }

    // A round with a clock pauses when the window deactivates or is minimized, with its pause overlay and
    // without the Pause sound, and waits for Resume.
    [Theory]
    [MemberData(nameof(TimedSetups))]
    public void LosingTheWindow_PausesATimedRound_UntilResume(string setupName)
    {
        GameViewModel sut = Start(SetupNamed(setupName));
        sut.IsTimed.Should().BeTrue();

        sut.PauseWhenInactive().Should().BeTrue();

        sut.IsPaused.Should().BeTrue("the existing pause overlay shows on return");
        sut.IsOverlayOpen.Should().BeTrue();
        _round!.State.Should().Be(GameRoundState.Paused, "the clock stops");
        _sounds.Verify(s => s.Play(SoundEffect.Pause), Times.Never, "no sound plays while the player is away");
        sut.PauseWhenInactive().Should().BeFalse("a paused round stays as it is");

        sut.ResumeCommand.Execute(null);
        sut.IsPaused.Should().BeFalse();
        _round.State.Should().Be(GameRoundState.Playing);
    }

    [Theory]
    [MemberData(nameof(UntimedSetups))]
    public void LosingTheWindow_LeavesAnUntimedRoundRunning(string setupName)
    {
        GameViewModel sut = Start(SetupNamed(setupName));
        sut.IsUntimed.Should().BeTrue();

        sut.PauseWhenInactive().Should().BeFalse("an untimed round keeps its own clock while the player is away");

        sut.IsPaused.Should().BeFalse("Casual's own clock is untouched");
        _round!.State.Should().Be(GameRoundState.Playing);
    }

    // Grok round 1, finding 4: a pause mid-trace cancels the trace, so a pointer-up lost while away submits nothing later.
    [Fact]
    public void LosingTheWindow_MidTrace_CancelsTheTrace_WithoutJudgingIt()
    {
        GameViewModel sut = Start(GameSetup.Tournament(GameMode.Standard));
        TileViewModel At(int[] cell) => sut.Tiles.Single(t => t.Row == cell[0] && t.Column == cell[1]);
        sut.BeginDragSelection(At(_star[0]));
        foreach (int[] cell in _star.Skip(1))
        {
            sut.ExtendDragSelection(At(cell));
        }

        sut.PauseWhenInactive().Should().BeTrue();

        sut.IsDragging.Should().BeFalse("the trace is canceled when the round pauses");
        sut.CurrentWord.Should().BeEmpty();
        sut.ResumeCommand.Execute(null);
        sut.ExtendDragSelection(At(_star[0]));
        sut.EndDragSelection();
        _engine.Verify(e => e.SubmitWord(It.IsAny<string>()), Times.Never, "nothing traced before the pause is judged");
    }

    [Fact]
    public void LosingTheWindow_DuringTheFinishPrompt_LeavesThePrompt()
    {
        GameViewModel sut = Start(GameSetup.Casual(GameMode.Standard));
        sut.FinishCommand.Execute(null);

        sut.PauseWhenInactive().Should().BeFalse();

        sut.IsConfirmingFinish.Should().BeTrue();
        sut.IsPaused.Should().BeFalse();
    }

    // Escape pauses a classic round, resumes it from the pause and answers Keep Playing on the Finish prompt,
    // and it never ends the round or leaves the screen.
    [Fact]
    public void Escape_PausesAndResumes_AndAnswersKeepPlaying_ButNeverEndsTheRound()
    {
        GameViewModel sut = Start(GameSetup.Casual(GameMode.Standard));

        sut.HandleEscape().Should().BeTrue();
        sut.IsPaused.Should().BeTrue();
        _sounds.Verify(s => s.Play(SoundEffect.Pause), Times.Once, "Escape pauses as the Pause button does");

        sut.HandleEscape().Should().BeTrue();
        sut.IsPaused.Should().BeFalse();

        sut.FinishCommand.Execute(null);
        sut.IsConfirmingFinish.Should().BeTrue();
        sut.HandleEscape().Should().BeTrue();

        sut.IsConfirmingFinish.Should().BeFalse("Escape is Keep Playing, never Finish");
        _round!.State.Should().Be(GameRoundState.Playing);
        _engine.Verify(e => e.EndRound(), Times.Never);
        _navigation.VerifyNoOtherCalls();
    }

    [Fact]
    public void Escape_InATimedRound_PausesIt_AndTheSecondResumesIt()
    {
        GameViewModel sut = Start(GameSetup.Tournament(GameMode.Standard));

        sut.HandleEscape().Should().BeTrue();
        _round!.State.Should().Be(GameRoundState.Paused);
        sut.HandleEscape().Should().BeTrue();

        _round.State.Should().Be(GameRoundState.Playing);
        _engine.Verify(e => e.EndRound(), Times.Never);
    }

    private static Dictionary<string, int[][]> Paths() => new(StringComparer.Ordinal)
    {
        ["STAR"] = _star,
        ["RAIL"] = _rail,
        ["SPOT"] = _spot,
        ["TONE"] = _tone,
        ["QUOTE"] = _quote,
        ["STAIN"] = _stain,
    };

    private static int Index(BoardCell cell) => (cell.Row * 4) + cell.Column;

    private static GameBoard Board() =>
        new([.. _letters.Select((row, r) => row.Select((letter, c) => new BoardCell(letter, r, c)).ToArray())]);

    private static async Task WaitFor(Func<bool> condition)
    {
        for (int i = 0; i < 200 && !condition(); i++)
        {
            await Task.Delay(5);
        }

        condition().Should().BeTrue();
    }

    private static void Trace(GameViewModel vm, int[][] path)
    {
        TileViewModel At(int[] cell) => vm.Tiles.Single(t => t.Row == cell[0] && t.Column == cell[1]);
        vm.BeginDragSelection(At(path[0]));
        foreach (int[] cell in path.Skip(1))
        {
            vm.ExtendDragSelection(At(cell));
        }

        vm.EndDragSelection();
    }

    private static GameSetup SetupNamed(string name) => name switch
    {
        "Tournament" => GameSetup.Tournament(GameMode.Standard),
        "TimedCustom" => GameSetup.Custom(GameMode.Standard, TimeSpan.FromMinutes(3), 3, hintsEnabled: false),
        "UntimedCustom" => GameSetup.Custom(GameMode.Standard, null, 3, hintsEnabled: false),
        _ => GameSetup.Casual(GameMode.Standard),
    };

    private GameViewModel Start(GameSetup setup)
    {
        _engine = new Mock<IGameEngine>();
        _engine.Setup(e => e.StartRound(It.IsAny<GameSetup>())).Returns((GameSetup s) =>
        {
            _round = new GameRound(Board(), s, _clock);
            if (GameEngine.SolvesAtStart(s))
            {
                _round.AllPossibleWords = _boardWords;
                _round.TotalPossibleWords = _boardWords.Length;
            }

            return _round;
        });
        _engine.Setup(e => e.SubmitWord(It.IsAny<string>())).Returns((string word) =>
        {
            string upper = word.ToUpperInvariant();
            WordStatus status = WordStatus.NotInDictionary;
            if (_boardWords.Contains(upper))
            {
                status = _round!.HasBeenSubmitted(upper) ? WordStatus.AlreadyFound : WordStatus.Valid;
            }

            var result = new WordResult(upper, status, status == WordStatus.Valid ? 1 : 0);
            _round!.AddWordResult(result);
            return result;
        });
        _engine.Setup(e => e.PauseRound()).Callback(() => _round!.State = GameRoundState.Paused);
        _engine.Setup(e => e.ResumeRound()).Callback(() => _round!.State = GameRoundState.Playing);
        _engine.Setup(e => e.EndRound()).Returns(() =>
        {
            _round!.State = GameRoundState.Ended;
            return _round;
        });

        var vm = new GameViewModel(
            _engine.Object,
            _navigation.Object,
            _achievements.Object,
            new Mock<IAchievementRepository>().Object,
            _highScores.Object,
            _statistics.Object,
            _audio.Object,
            new FakeGameSession(setup),
            new Mock<IToastService>().Object,
            _effects,
            StubDaily.Create(),
            NullLogger<GameViewModel>.Instance,
            new HintService());
        _created.Add(vm);
        return vm;
    }
}
