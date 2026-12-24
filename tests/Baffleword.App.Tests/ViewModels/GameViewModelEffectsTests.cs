// <copyright file="GameViewModelEffectsTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Baffleword.Audio;
using Baffleword.Core.Models;
using Baffleword.Core.Repositories;
using Baffleword.Core.Services;
using Baffleword.Core.Setup;
using Baffleword.Fx;
using Baffleword.Fx.Engine;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// View model: a classic round raises the matching effect events through the injected effects service,
/// and with reduced motion the recorded events replay without any shake. Also the valid-word sound tiers.
/// </summary>
public sealed class GameViewModelEffectsTests : IDisposable
{
    private const float TileSize = 72f;

    // The 4x4 test board (A to P, row-major) as the view would publish it.
    private static readonly FxBoardLayout _layout = FxBoardLayout.Grid(8f, 8f, 4, 4, TileSize, 8f);

    // A snake through the board: every prefix is a valid drag path.
    private static readonly int[] _snake = [0, 1, 2, 3, 7, 6, 5, 4, 8, 9, 10, 11];

    private readonly Mock<IGameEngine> _gameEngine = new();
    private readonly Mock<INavigationService> _navigation = new();
    private readonly Mock<IAchievementService> _achievementService = new();
    private readonly Mock<IHighScoreService> _highScoreService = new();
    private readonly Mock<IStatisticsService> _statisticsService = new();
    private readonly Mock<IAudioManager> _audioManager = new();
    private readonly Mock<ISoundEffectPlayer> _soundEffects = new();
    private readonly ManualTimeProvider _clock = new();
    private readonly RecordingFxService _effects = new();
    private readonly GameViewModel _sut;

    public GameViewModelEffectsTests()
    {
        string[] letters = ["A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L", "M", "N", "O", "P"];
        BoardCell[][] cells = Enumerable.Range(0, 4)
            .Select(r => Enumerable.Range(0, 4).Select(c => new BoardCell(letters[(r * 4) + c], r, c)).ToArray())
            .ToArray();
        var round = new GameRound(new GameBoard(cells), TimeSpan.FromMinutes(3), 3, GameMode.Standard, _clock);
        _audioManager.Setup(a => a.SoundEffects).Returns(_soundEffects.Object);
        _gameEngine.Setup(g => g.StartRound(It.IsAny<GameSetup>())).Returns(round);
        _gameEngine.Setup(g => g.EndRound()).Returns(() =>
        {
            round.State = GameRoundState.Ended;
            return round;
        });
        _statisticsService.Setup(s => s.GetStatisticsAsync()).ReturnsAsync(new GameStatistics());
        _achievementService.Setup(a => a.CheckAchievements(It.IsAny<GameRound>(), It.IsAny<GameStatistics>())).Returns([]);

        _sut = new GameViewModel(
            _gameEngine.Object,
            _navigation.Object,
            _achievementService.Object,
            new Mock<IAchievementRepository>().Object,
            _highScoreService.Object,
            _statisticsService.Object,
            _audioManager.Object,
            new FakeGameSession(),
            new Mock<IToastService>().Object,
            _effects,
            StubDaily.Create(),
            NullLogger<GameViewModel>.Instance);
        _sut.UpdateBoardLayout(_layout);
    }

    public static TheoryData<WordStatus> RejectedStatuses => new()
    {
        WordStatus.NotInDictionary,
        WordStatus.NotOnBoard,
        WordStatus.AlreadyFound,
    };

    public static TheoryData<int, SoundEffect> SoundTiers => new()
    {
        { 3, SoundEffect.WordValid },
        { 4, SoundEffect.WordValid },
        { 5, SoundEffect.WordValidLong },
        { 6, SoundEffect.WordValidLong },
        { 7, SoundEffect.WordValidEpic },
        { 8, SoundEffect.WordValidEpic },
        { 12, SoundEffect.WordValidEpic },
    };

    [Fact]
    public void Constructor_ThrowsOnNullEffects()
    {
        Action act = () => _ = new GameViewModel(
            _gameEngine.Object,
            _navigation.Object,
            _achievementService.Object,
            new Mock<IAchievementRepository>().Object,
            _highScoreService.Object,
            _statisticsService.Object,
            _audioManager.Object,
            new FakeGameSession(),
            new Mock<IToastService>().Object,
            null!,
            StubDaily.Create(),
            NullLogger<GameViewModel>.Instance);

        act.Should().Throw<ArgumentNullException>().WithParameterName("effects");
    }

    [Fact]
    public void UpdateBoardLayout_PublishesTheTileRectanglesToTheEffects()
    {
        _effects.BoardLayout.Should().BeSameAs(_layout);
    }

    [Fact]
    public void TracingTiles_RaisesTileSelectedForEachTile_AndAGrowingPath()
    {
        Trace(0, 1, 5);

        _effects.CommandsOf<TileSelectedCommand>().Select(c => c.Tile).Should().Equal(Tile(0), Tile(1), Tile(5));
        _effects.CommandsOf<PathUpdatedCommand>().Select(c => c.Points.ToArray()).Should().BeEquivalentTo(
            new[] { Centers(0), Centers(0, 1), Centers(0, 1, 5) },
            options => options.WithStrictOrdering());
        _effects.CommandsOf<PathUpdatedCommand>().Should().OnlyContain(c => Math.Abs(c.UnitSize - TileSize) < 0.001f, "the trail scales with the published tiles");
    }

    [Fact]
    public void Backtracking_ShortensThePath_WithoutSelectingAgain()
    {
        Trace(0, 1);
        _sut.ExtendDragSelection(_sut.Tiles[0]);

        _effects.CommandsOf<TileSelectedCommand>().Should().HaveCount(2);
        _effects.CommandsOf<PathUpdatedCommand>()[^1].Points.Should().Equal(Centers(0));
    }

    [Fact]
    public void ValidWord_RaisesWordAcceptedWithLengthAndScore_ThenTheScorePop_ThenFadesTheTrail()
    {
        Accept(5, points: 2);

        WordAcceptedCommand accepted = _effects.CommandsOf<WordAcceptedCommand>().Should().ContainSingle().Subject;
        accepted.Tiles.Should().Equal(_snake.Take(5).Select(Tile));
        accepted.WordLength.Should().Be(5);
        accepted.Score.Should().Be(2);

        ScorePoppedCommand score = _effects.CommandsOf<ScorePoppedCommand>().Should().ContainSingle().Subject;
        score.Text.Should().Be("+2");
        FxRect last = Tile(_snake[4]);
        score.Position.X.Should().Be(last.Center.X, "the score pops over the word's last tile");
        score.Position.Y.Should().BeInRange(last.Y, last.Center.Y);

        _effects.CommandsOf<WordRejectedCommand>().Should().BeEmpty();
        List<FxCommand> commands = [.. _effects.Commands];
        int acceptedAt = commands.IndexOf(accepted);
        int scoreAt = commands.IndexOf(score);
        commands[^1].Should().BeOfType<PathUpdatedCommand>().Which.Points.Should().BeEmpty("releasing fades the trail");
        acceptedAt.Should().BeLessThan(scoreAt, "the burst lands before the score rises");
        scoreAt.Should().BeLessThan(commands.Count - 1, "the trail is released after the word has tinted it");
    }

    [Fact]
    public void AcceptedWords_ScaleTheirBurst_WithWordLength()
    {
        Accept(3, points: 1);
        Accept(8, points: 11);

        IReadOnlyList<WordAcceptedCommand> words = _effects.CommandsOf<WordAcceptedCommand>();
        words.Select(w => (w.WordLength, w.Score)).Should().Equal((3, 1), (8, 11));
        FxEngine.IntensityForWordLength(words[0].WordLength).Should().Be(0f);
        FxEngine.IntensityForWordLength(words[1].WordLength).Should().Be(1f);

        long shortBurst = ParticlesSpawnedBy(words[0]);
        long longBurst = ParticlesSpawnedBy(words[1]);
        longBurst.Should().BeGreaterThan(shortBurst * 2, "an eight-letter word bursts with far more sparks and confetti");
    }

    [Theory]
    [MemberData(nameof(RejectedStatuses))]
    public void InvalidWord_RaisesWordRejectedOnTheTracedTiles(WordStatus status)
    {
        _gameEngine.Setup(g => g.SubmitWord("ABC")).Returns(new WordResult("ABC", status, 0));

        Trace(0, 1, 2);
        _sut.EndDragSelection();

        _effects.CommandsOf<WordRejectedCommand>().Should().ContainSingle().Which.Tiles.Should().Equal(Tile(0), Tile(1), Tile(2));
        _effects.CommandsOf<WordAcceptedCommand>().Should().BeEmpty();
        _effects.CommandsOf<ScorePoppedCommand>().Should().BeEmpty();
        _effects.Commands[^1].Should().BeOfType<PathUpdatedCommand>().Which.Points.Should().BeEmpty();
    }

    [Fact]
    public void TooShortWord_RaisesNoWordEffect_AndOnlyFadesTheTrail()
    {
        _gameEngine.Setup(g => g.SubmitWord("AB")).Returns(new WordResult("AB", WordStatus.TooShort, 0));

        Trace(0, 1);
        _sut.EndDragSelection();

        _gameEngine.Verify(g => g.SubmitWord("AB"), Times.Once);
        _effects.CommandsOf<WordRejectedCommand>().Should().BeEmpty("a slip of two tiles stays as quiet as in M0");
        _effects.CommandsOf<WordAcceptedCommand>().Should().BeEmpty();
        _effects.Commands[^1].Should().BeOfType<PathUpdatedCommand>().Which.Points.Should().BeEmpty();
    }

    [Fact]
    public void SingleTileRelease_RaisesNoWordEffect_AndOnlyFadesTheTrail()
    {
        Trace(0);
        _sut.EndDragSelection();

        _gameEngine.Verify(g => g.SubmitWord(It.IsAny<string>()), Times.Never);
        _effects.CommandsOf<WordRejectedCommand>().Should().BeEmpty();
        _effects.CommandsOf<WordAcceptedCommand>().Should().BeEmpty();
        _effects.CommandsOf<PathUpdatedCommand>().Select(c => c.Points.Length).Should().Equal(1, 0);
    }

    [Fact]
    public void Pause_ClearsEffects()
    {
        Trace(0, 1);

        _sut.PauseCommand.Execute(null);

        _effects.CommandsOf<ClearEffectsCommand>().Should().ContainSingle();
    }

    [Fact]
    public async Task RoundEnd_ClearsEffects()
    {
        _clock.Advance(TimeSpan.FromMinutes(3));

        await _sut.OnClockTickAsync();

        _effects.CommandsOf<ClearEffectsCommand>().Should().ContainSingle();
    }

    [Fact]
    public void Quit_ClearsEffects()
    {
        _sut.QuitCommand.Execute(null);

        _effects.CommandsOf<ClearEffectsCommand>().Should().ContainSingle();
    }

    [Fact]
    public void ReducedMotion_RecordedRound_ReplaysWithoutAnyShake()
    {
        // With reduced motion (applied by the effects settings at start-up) the round raises the same
        // events, and the engine that renders them never shakes the board or wiggles a tile.
        _effects.SetReducedMotion(true);
        PlayMixedRound();

        MotionTrace trace = Replay(_effects.Commands);

        trace.MaxShake.Should().Be(0f, "reduced motion must not shake the board");
        trace.MaxWiggle.Should().Be(0f, "reduced motion must not shake a tile's head");
        trace.MinTimeScale.Should().Be(1f, "reduced motion must not hit-stop");
        _effects.CommandsOf<WordRejectedCommand>().Should().NotBeEmpty("the round still rejects a word, just without motion");
    }

    [Fact]
    public void FullMotion_SameRound_DoesShake()
    {
        // Control for the test above: the same round really shakes when reduced motion is off.
        PlayMixedRound();

        MotionTrace trace = Replay(_effects.Commands);

        trace.MaxShake.Should().BeGreaterThan(0f);
        trace.MaxWiggle.Should().BeGreaterThan(0f);
    }

    [Theory]
    [MemberData(nameof(SoundTiers))]
    public void ValidWord_PlaysTheConfirmationTierForItsLength(int length, SoundEffect expected)
    {
        GameViewModel.ValidWordSound(length).Should().Be(expected);

        Accept(length, points: 1);

        _soundEffects.Verify(p => p.Play(expected), Times.Once);
        foreach (SoundEffect other in new[] { SoundEffect.WordValid, SoundEffect.WordValidLong, SoundEffect.WordValidEpic }.Where(e => e != expected))
        {
            _soundEffects.Verify(p => p.Play(other), Times.Never);
        }
    }

    [Fact]
    public void InvalidWord_StillPlaysTheInvalidSound()
    {
        _gameEngine.Setup(g => g.SubmitWord("ABCDH")).Returns(new WordResult("ABCDH", WordStatus.NotInDictionary, 0));

        Trace([.. _snake.Take(5)]);
        _sut.EndDragSelection();

        _soundEffects.Verify(p => p.Play(SoundEffect.WordInvalid), Times.Once);
        _soundEffects.Verify(p => p.Play(SoundEffect.WordValid), Times.Never);
    }

    public void Dispose() => _sut.Dispose();

    private static FxRect Tile(int index) => _layout.Tiles[index];

    private static FxPoint[] Centers(params int[] indices) => [.. indices.Select(i => Tile(i).Center)];

    private static long ParticlesSpawnedBy(WordAcceptedCommand command)
    {
        using var engine = new FxEngine(new FxEngineOptions { WarmupOnFirstFrame = false });
        engine.Apply(command);
        for (int i = 0; i < 30; i++)
        {
            engine.Step();
        }

        return engine.ParticlesSpawned;
    }

    private static MotionTrace Replay(IReadOnlyList<FxCommand> commands)
    {
        using var engine = new FxEngine(new FxEngineOptions { WarmupOnFirstFrame = false, Quality = FxQualityMode.High });
        float maxShake = 0f;
        float maxWiggle = 0f;
        float minScale = 1f;

        void Observe()
        {
            ShakeSample shake = engine.CurrentShake;
            maxShake = Math.Max(maxShake, Math.Max(Math.Abs(shake.OffsetX), Math.Max(Math.Abs(shake.OffsetY), Math.Abs(shake.RotationDegrees))));
            maxWiggle = Math.Max(maxWiggle, engine.CurrentWiggle);
            minScale = Math.Min(minScale, engine.CurrentTimeScale);
        }

        foreach (FxCommand command in commands)
        {
            engine.Apply(command);
            for (int i = 0; i < 4; i++)
            {
                engine.Step();
                Observe();
            }
        }

        for (int i = 0; i < 90; i++)
        {
            engine.Step();
            Observe();
        }

        return new MotionTrace(maxShake, maxWiggle, minScale);
    }

    private void Trace(params int[] path)
    {
        _sut.BeginDragSelection(_sut.Tiles[path[0]]);
        foreach (int index in path.Skip(1))
        {
            _sut.ExtendDragSelection(_sut.Tiles[index]);
        }
    }

    private void Accept(int length, int points)
    {
        int[] path = [.. _snake.Take(length)];
        string word = string.Concat(path.Select(i => _sut.Tiles[i].Letter));
        _gameEngine.Setup(g => g.SubmitWord(word)).Returns(new WordResult(word, WordStatus.Valid, points));
        Trace(path);
        _sut.EndDragSelection();
    }

    private void PlayMixedRound()
    {
        _gameEngine.Setup(g => g.SubmitWord("MNO")).Returns(new WordResult("MNO", WordStatus.NotInDictionary, 0));
        Trace(12, 13, 14);
        _sut.EndDragSelection();
        Accept(7, points: 5);
        _gameEngine.Setup(g => g.SubmitWord("AFK")).Returns(new WordResult("AFK", WordStatus.NotOnBoard, 0));
        Trace(0, 5, 10);
        _sut.EndDragSelection();
    }

    private readonly record struct MotionTrace(float MaxShake, float MaxWiggle, float MinTimeScale);
}
