// <copyright file="GameEngineSetupTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Services;

using AwesomeAssertions;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// Rounds start from a <see cref="GameSetup"/>: a seed always plays the same board, a Tournament setup plays exactly
/// like the classic rules, and the round carries its setup.
/// </summary>
public sealed class GameEngineSetupTests
{
    private static readonly BoardSeed _seed = new(42UL);

    private readonly Mock<IWordValidator> _wordValidator = new();
    private readonly Mock<IBoardSolver> _boardSolver = new();
    private readonly Mock<IScoringService> _scoringService = new();
    private readonly ManualTimeProvider _clock = new();

    [Theory]
    [InlineData(GameMode.Standard)]
    [InlineData(GameMode.BigBoard)]
    [InlineData(GameMode.SuperBoard)]
    public void StartRound_WithASeed_ProducesIdenticalBoardsFromAnyGenerator(GameMode board)
    {
        // Two engines whose generators draw unseeded boards from different random sources: only the seed decides.
        GameEngine first = Engine(new BoardGenerator(NullLogger<BoardGenerator>.Instance, new System.Random(1)));
        GameEngine second = Engine(new BoardGenerator(NullLogger<BoardGenerator>.Instance, new System.Random(2)));
        GameSetup setup = GameSetup.Tournament(board, _seed);

        string[] firstBoard = Letters(first.StartRound(setup).Board);
        string[] secondBoard = Letters(second.StartRound(setup).Board);
        string[] direct = Letters(new BoardGenerator(NullLogger<BoardGenerator>.Instance).Generate(board, _seed));

        firstBoard.Should().Equal(secondBoard, "the same seed must give the same board whatever the generator's own random source");
        firstBoard.Should().Equal(direct, "a seeded round plays the board BoardGenerator.Generate(mode, seed) defines");
    }

    [Fact]
    public void StartRound_WithSeed42OnStandard_PlaysTheGoldenBoard()
    {
        GameEngine engine = Engine(new BoardGenerator(NullLogger<BoardGenerator>.Instance));

        GameRound round = engine.StartRound(GameSetup.Tournament(GameMode.Standard, _seed));

        Letters(round.Board).Should().Equal("T P S W", "V A N E", "I N N E", "U P M D");
    }

    [Fact]
    public void StartRound_WithASeed_UsesTheSeededGenerator()
    {
        var generator = new Mock<IBoardGenerator>();
        generator.Setup(g => g.Generate(It.IsAny<GameMode>(), It.IsAny<BoardSeed>())).Returns(CreateTestBoard);
        GameEngine engine = Engine(generator.Object);

        engine.StartRound(GameSetup.Tournament(GameMode.BigBoard, _seed));

        generator.Verify(g => g.Generate(GameMode.BigBoard, _seed), Times.Once);
        generator.Verify(g => g.Generate(It.IsAny<GameMode>()), Times.Never);
    }

    [Fact]
    public void StartRound_WithoutASeed_DrawsAFreshSeed_AndPlaysItsBoard_SoEveryRoundHasABoardCode()
    {
        // M4: a random board is the board of a fresh seed, so its results can share it as a board code. The setup
        // stays unseeded, so the round still belongs to the plain Tournament table.
        var generator = new Mock<IBoardGenerator>();
        generator.Setup(g => g.Generate(It.IsAny<GameMode>(), It.IsAny<BoardSeed>())).Returns(CreateTestBoard);
        var seeds = SeededRandomSource.FromSeed(99UL);
        SeededRandomSource expected = SeededRandomSource.FromSeed(99UL);
        var drawn = new BoardSeed(((ulong)expected.NextUInt32() << 32) | expected.NextUInt32());
        GameEngine engine = Engine(generator.Object, seeds);

        GameRound round = engine.StartRound(GameSetup.Tournament(GameMode.SuperBoard));

        round.BoardSeed.Should().Be(drawn, "the engine draws the seed from its seed source, high word first");
        round.Setup.BoardSeed.Should().BeNull("the setup is still the plain Tournament setup");
        round.Setup.Should().Be(GameSetup.Tournament(GameMode.SuperBoard));
        generator.Verify(g => g.Generate(GameMode.SuperBoard, drawn), Times.Once);
        generator.Verify(g => g.Generate(It.IsAny<GameMode>()), Times.Never);
    }

    [Fact]
    public void StartRound_WithoutASeedSource_DrawsAFreshSeedForEveryRound()
    {
        GameEngine engine = Engine(new BoardGenerator(NullLogger<BoardGenerator>.Instance));

        HashSet<BoardSeed> seeds = [.. Enumerable.Range(0, 8).Select(_ => engine.StartRound(GameSetup.Tournament(GameMode.Standard)).BoardSeed!.Value)];

        seeds.Should().HaveCount(8, "each round's seed comes from fresh entropy");
    }

    [Fact]
    public void ARandomRoundsSeed_ReplaysItsBoardExactly()
    {
        var generator = new BoardGenerator(NullLogger<BoardGenerator>.Instance);
        GameEngine engine = Engine(generator);

        GameRound random = engine.StartRound(GameSetup.Tournament(GameMode.BigBoard));
        GameRound replay = engine.StartRound(GameSetup.Tournament(GameMode.BigBoard, random.BoardSeed!.Value));

        Letters(replay.Board).Should().Equal(Letters(random.Board), "the shared code of a random board plays that same board");
        replay.BoardSeed.Should().Be(random.BoardSeed);
    }

    [Fact]
    public void StartRound_KeepsTheSetupOnTheRound()
    {
        var generator = new Mock<IBoardGenerator>();
        generator.Setup(g => g.Generate(It.IsAny<GameMode>(), It.IsAny<BoardSeed>())).Returns(CreateTestBoard);
        GameEngine engine = Engine(generator.Object);
        GameSetup setup = GameSetup.Tournament(GameMode.BigBoard);

        GameRound round = engine.StartRound(setup);

        round.Setup.Should().BeSameAs(setup);
        engine.CurrentRound.Should().BeSameAs(round);
    }

    [Theory]
    [InlineData(GameMode.Standard)]
    [InlineData(GameMode.BigBoard)]
    [InlineData(GameMode.SuperBoard)]
    public void StartRound_TournamentSetup_PlaysExactlyLikeTheClassicRules(GameMode board)
    {
        // Same seed source, two ways in: the setup, and the classic rules from GameModeConfig.
        GameModeConfig classic = GameModeConfig.ForMode(board);
        GameEngine viaSetup = Engine(new BoardGenerator(NullLogger<BoardGenerator>.Instance), SeededRandomSource.FromSeed(7UL));
        GameEngine viaRules = Engine(new BoardGenerator(NullLogger<BoardGenerator>.Instance), SeededRandomSource.FromSeed(7UL));

        GameRound setupRound = viaSetup.StartRound(GameSetup.Tournament(board));
        GameRound rulesRound = viaRules.StartRound(TimeSpan.FromSeconds(classic.DefaultTimerSeconds), classic.MinWordLength, board);

        Letters(setupRound.Board).Should().Equal(Letters(rulesRound.Board), "the same dice are shuffled and rolled the same way");
        setupRound.TimerDuration.Should().Be(rulesRound.TimerDuration);
        setupRound.MinimumWordLength.Should().Be(rulesRound.MinimumWordLength);
        setupRound.Mode.Should().Be(board);
        rulesRound.Setup.Should().Be(setupRound.Setup, "the classic rules are the Tournament setup");
    }

    [Fact]
    public void SubmitWord_InATournamentRound_ValidatesAndScoresWithTheBoardsRules()
    {
        var generator = new Mock<IBoardGenerator>();
        generator.Setup(g => g.Generate(It.IsAny<GameMode>(), It.IsAny<BoardSeed>())).Returns(CreateTestBoard);
        _wordValidator.Setup(v => v.Validate("TRAIN", It.IsAny<GameBoard>(), 4)).Returns(WordStatus.Valid);
        _scoringService.Setup(s => s.CalculateWordScore("TRAIN", GameMode.BigBoard)).Returns(2);
        GameEngine engine = Engine(generator.Object);
        engine.StartRound(GameSetup.Tournament(GameMode.BigBoard));

        WordResult result = engine.SubmitWord("train");

        result.Points.Should().Be(2);
        _wordValidator.Verify(v => v.Validate("TRAIN", It.IsAny<GameBoard>(), 4), Times.Once);
        _scoringService.Verify(s => s.CalculateWordScore("TRAIN", GameMode.BigBoard), Times.Once);
    }

    [Fact]
    public void StartRound_FromOtherRules_StartsACustomRound()
    {
        var generator = new Mock<IBoardGenerator>();
        generator.Setup(g => g.Generate(It.IsAny<GameMode>(), It.IsAny<BoardSeed>())).Returns(CreateTestBoard);
        GameEngine engine = Engine(generator.Object);

        GameRound round = engine.StartRound(TimeSpan.FromMinutes(2), 3, GameMode.BigBoard);

        round.Setup.Style.Should().Be(PlayStyle.Custom);
        round.Setup.Board.Should().Be(GameMode.BigBoard);
    }

    [Fact]
    public void StartRound_WithNullSetup_Throws()
    {
        GameEngine engine = Engine(new Mock<IBoardGenerator>().Object);

        Action act = () => engine.StartRound(null!);

        act.Should().Throw<ArgumentNullException>().WithParameterName("setup");
    }

    [Fact]
    public void UntimedRound_Lifecycle_PlaysPausesAndOnlyEndsWhenFinished()
    {
        // M3: a Casual round has no timer. Hours of play never end it; pausing still works; Finish (EndRound) ends it.
        var generator = new Mock<IBoardGenerator>();
        generator.Setup(g => g.Generate(It.IsAny<GameMode>(), It.IsAny<BoardSeed>())).Returns(CreateTestBoard);
        _boardSolver.Setup(s => s.Solve(It.IsAny<GameBoard>(), 3)).Returns(["ABE", "BAD", "FEB"]);
        _wordValidator.Setup(v => v.Validate("ABE", It.IsAny<GameBoard>(), 3)).Returns(WordStatus.Valid);
        GameEngine engine = Engine(generator.Object);

        GameRound round = engine.StartRound(GameSetup.Casual(GameMode.Standard));
        _clock.Advance(TimeSpan.FromHours(2));
        engine.SubmitWord("abe").Status.Should().Be(WordStatus.Valid, "an untimed round is still being played after two hours");
        engine.PauseRound();
        _clock.Advance(TimeSpan.FromHours(1));
        engine.ResumeRound();
        _clock.Advance(TimeSpan.FromMinutes(1));

        round.State.Should().Be(GameRoundState.Playing);
        round.IsOutOfTime.Should().BeFalse();
        round.ElapsedPlayTime.Should().Be(TimeSpan.FromMinutes(121), "paused time is not play time");

        GameRound finished = engine.EndRound();

        finished.Should().BeSameAs(round);
        finished.State.Should().Be(GameRoundState.Ended);
        finished.ValidWordCount.Should().Be(1);
        engine.CurrentRound.Should().BeNull();
    }

    [Fact]
    public void CasualAndHintedRounds_SolveTheBoardWhenTheyStart_AndReuseItAtTheEnd()
    {
        var generator = new Mock<IBoardGenerator>();
        generator.Setup(g => g.Generate(It.IsAny<GameMode>(), It.IsAny<BoardSeed>())).Returns(CreateTestBoard);
        _boardSolver.Setup(s => s.Solve(It.IsAny<GameBoard>(), It.IsAny<int>())).Returns(["ABE", "BAD"]);
        GameEngine engine = Engine(generator.Object);

        GameRound casual = engine.StartRound(GameSetup.Casual(GameMode.Standard));
        casual.AllPossibleWords.Should().Equal("ABE", "BAD");
        casual.TotalPossibleWords.Should().Be(2);
        engine.EndRound();
        _boardSolver.Verify(s => s.Solve(It.IsAny<GameBoard>(), It.IsAny<int>()), Times.Once, "the end of the round reuses the solution");

        GameRound hinted = engine.StartRound(GameSetup.Custom(GameMode.Standard, TimeSpan.FromMinutes(4), 4, hintsEnabled: true));
        hinted.AllPossibleWords.Should().NotBeNull("hints need the board's words from the start");
        engine.EndRound();
    }

    [Theory]
    [InlineData(PlayStyle.Tournament)]
    [InlineData(PlayStyle.Custom)]
    public void TournamentAndUnhintedCustomRounds_SolveOnlyWhenTheyEnd(PlayStyle style)
    {
        var generator = new Mock<IBoardGenerator>();
        generator.Setup(g => g.Generate(It.IsAny<GameMode>(), It.IsAny<BoardSeed>())).Returns(CreateTestBoard);
        _boardSolver.Setup(s => s.Solve(It.IsAny<GameBoard>(), It.IsAny<int>())).Returns(["ABE"]);
        GameEngine engine = Engine(generator.Object);
        GameSetup setup = style == PlayStyle.Tournament
            ? GameSetup.Tournament(GameMode.Standard)
            : GameSetup.Custom(GameMode.Standard, TimeSpan.FromMinutes(4), 4, hintsEnabled: false);

        GameRound round = engine.StartRound(setup);

        round.AllPossibleWords.Should().BeNull("Tournament keeps its classic flow: the board is solved at the end");
        _boardSolver.Verify(s => s.Solve(It.IsAny<GameBoard>(), It.IsAny<int>()), Times.Never);
        engine.EndRound().TotalPossibleWords.Should().Be(1);
    }

    private static string[] Letters(GameBoard board) =>
        Enumerable.Range(0, board.Rows)
            .Select(row => string.Join(' ', Enumerable.Range(0, board.Columns).Select(col => board[row, col].IsBlocked ? "#" : board[row, col].Letter)))
            .ToArray();

    private static GameBoard CreateTestBoard()
    {
        BoardCell[][] cells = Enumerable.Range(0, 4)
            .Select(row => Enumerable.Range(0, 4).Select(col => new BoardCell(((char)('A' + (row * 4) + col)).ToString(), row, col)).ToArray())
            .ToArray();
        return new GameBoard(cells);
    }

    private GameEngine Engine(IBoardGenerator generator, IRandomSource? seedSource = null) =>
        new(generator, _wordValidator.Object, _boardSolver.Object, _scoringService.Object, _clock, NullLogger<GameEngine>.Instance, seedSource);
}
