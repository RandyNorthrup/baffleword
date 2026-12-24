// <copyright file="CascadeRollerTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Moq;
using Xunit;

/// <summary>
/// The cascade re-roll. The tiles a word used burst, the tiles above fall, and the burst dice drop in again,
/// rolled on the session's seeded stream: every die stays on the board once, and the same seed and burst always give
/// the same board. The golden boards come from an independent Python port of PCG32 and the documented order of draws.
/// </summary>
public sealed class CascadeRollerTests
{
    private static readonly BoardSeed _seed = new(42);

    // The classic deal of seed 42 (Standard dice), row by row: T P S W / V A N E / I N N E / U P M D.
    private static readonly string[] _deal42 = ["T", "P", "S", "W", "V", "A", "N", "E", "I", "N", "N", "E", "U", "P", "M", "D"];

    [Fact]
    public void TheDealOfSeed42_IsTheGoldenBoard()
    {
        ArcadeBoard board = ArcadeBoardFactory.Deal(GameMode.Standard, _seed);

        board.Tiles.Select(tile => tile.Face).Should().Equal(_deal42);
        board.Tiles.Select(tile => tile.Die).Should().Equal(13, 2, 12, 4, 7, 1, 15, 11, 8, 0, 10, 9, 5, 3, 14, 6);
    }

    [Fact]
    public void ACascade_DropsTheTilesAbove_AndRollsTheBurstDiceIn_AsTheGoldenBoard()
    {
        ArcadeBoard board = ArcadeBoardFactory.Deal(GameMode.Standard, _seed);
        CascadeRoller roller = Roller(_seed);
        int fallingP = board.TileAt(new TilePosition(0, 1)).Id;
        int fallingS = board.TileAt(new TilePosition(0, 2)).Id;

        CascadeResult result = roller.Cascade(board, [new(1, 1), new(1, 2), new(2, 2)]);

        board.Tiles.Select(tile => tile.Face).Should().Equal("T", "B", "N", "W", "V", "P", "Z", "E", "I", "N", "S", "E", "U", "P", "M", "D");
        board.Tiles.Select(tile => tile.Die).Should().Equal(13, 1, 10, 4, 7, 2, 15, 11, 8, 0, 12, 9, 5, 3, 14, 6);
        result.Burst.Select(burst => burst.Position).Should().Equal(new TilePosition(1, 1), new TilePosition(1, 2), new TilePosition(2, 2));
        result.Moves.Should().Equal(
            new TileMove(fallingP, new TilePosition(0, 1), new TilePosition(1, 1)),
            new TileMove(fallingS, new TilePosition(0, 2), new TilePosition(2, 2)));
        result.Drops.Select(drop => (drop.To, drop.Rows)).Should().Equal((new TilePosition(0, 1), 1), (new TilePosition(0, 2), 2), (new TilePosition(1, 2), 2));
        result.Drops.Select(drop => drop.TileId).Should().Equal([16, 17, 18], "new tiles take the next ids");
        board.TileAt(new TilePosition(1, 1)).Id.Should().Be(fallingP, "a falling tile keeps its id");
    }

    [Fact]
    public void ACascadeOnAnotherStream_RollsOtherFaces_AsTheGoldenBoard()
    {
        ArcadeBoard board = ArcadeBoardFactory.Deal(GameMode.Standard, _seed);

        Roller(new BoardSeed(0x0A4D_6E5F_3B2C_1907)).Cascade(board, [new(0, 0), new(1, 0), new(2, 0), new(3, 0)]);

        board.Tiles.Select(tile => tile.Face).Should().Equal("O", "P", "S", "W", "D", "A", "N", "E", "T", "N", "N", "E", "T", "P", "M", "D");
        board.Tiles.Select(tile => tile.Die).Should().Equal(5, 2, 12, 4, 7, 1, 15, 11, 13, 0, 10, 9, 8, 3, 14, 6);
    }

    [Fact]
    public void ManyCascades_KeepEveryDieOnTheBoardOnce_AndEveryFaceOneOfItsDie()
    {
        ArcadeBoard board = ArcadeBoardFactory.Deal(GameMode.BigBoard, new BoardSeed(9));
        CascadeRoller roller = Roller(new BoardSeed(9), nextTileId: 25);
        var picker = SeededRandomSource.FromSeed(77);

        for (int round = 0; round < 200; round++)
        {
            TilePosition[] burst = [.. board.Positions.Where(_ => picker.NextInt(4) == 0).Take(8)];
            roller.Cascade(board, burst);
        }

        board.Tiles.Select(tile => tile.Die).Should().BeEquivalentTo(Enumerable.Range(0, board.Dice.Count));
        board.Tiles.Should().AllSatisfy(tile => board.Dice[tile.Die].Faces.Should().Contain(tile.Face));
        board.Tiles.Select(tile => tile.Id).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void TheSameSeedAndBursts_GiveTheSameBoard()
    {
        static string[] Play()
        {
            ArcadeBoard board = ArcadeBoardFactory.Deal(GameMode.Standard, new BoardSeed(5));
            CascadeRoller roller = Roller(new BoardSeed(5));
            roller.Cascade(board, [new(0, 0), new(0, 1)]);
            roller.Cascade(board, [new(3, 3), new(2, 3), new(2, 2)]);
            return [.. board.Tiles.Select(tile => tile.Face + tile.Die)];
        }

        Play().Should().Equal(Play());
    }

    [Fact]
    public void TheSpawnTable_GivesTheGoldenTilesTheirModifiers_OneDrawPerEntry_UpToEachMaximum()
    {
        ArcadeBoard board = ArcadeBoardFactory.Deal(GameMode.Standard, _seed);
        CascadeRoller roller = Roller(_seed, [new(GoldModifier.ModifierId, 0.5, 2), new(WildcardModifier.ModifierId, 0.25, 1)]);

        roller.Spawn(board, [.. board.Positions]);

        string?[] modifiers = [.. board.Tiles.Select(tile => tile.Modifier?.Id)];
        modifiers.Should().Equal("gold", null, "wildcard", null, "gold", null, null, null, null, null, null, null, null, null, null, null);
    }

    [Fact]
    public void ASpawnChanceOfOne_FillsSquaresInReadingOrder_UntilTheMaximum()
    {
        ArcadeBoard board = ArcadeBoardFactory.Deal(GameMode.Standard, _seed);
        CascadeRoller roller = Roller(_seed, [new(GoldModifier.ModifierId, 1.0, 3)]);

        roller.Spawn(board, [.. board.Positions]);

        board.Tiles.Take(3).Should().AllSatisfy(tile => tile.Has(GoldModifier.ModifierId).Should().BeTrue());
        board.Count(GoldModifier.ModifierId).Should().Be(3, "the maximum caps the board");
    }

    [Fact]
    public void ABoardThatRunsDry_RollsItsNewTilesAgain_UpToTheAttemptLimit()
    {
        ArcadeBoard board = ArcadeBoardFactory.Deal(GameMode.Standard, _seed);
        var solver = new Mock<IBoardSolver>();
        int calls = 0;
        solver.Setup(s => s.Solve(It.IsAny<GameBoard>(), It.IsAny<int>())).Returns(() => ++calls < 3 ? ["ONE"] : ["ONE", "TWO", "THREE"]);
        CascadeRoller roller = Roller(_seed, health: new BoardHealth(solver.Object, 3, 3));

        CascadeResult result = roller.Cascade(board, [new(1, 1), new(1, 2), new(2, 2)]);

        result.HealthRerolls.Should().Be(2, "the board held one word twice, then three");
        board.Tiles.Select(tile => tile.Die).Should().BeEquivalentTo(Enumerable.Range(0, 16));
    }

    [Fact]
    public void ABoardThatNeverRecovers_StopsRollingAtTheAttemptLimit()
    {
        ArcadeBoard board = ArcadeBoardFactory.Deal(GameMode.Standard, _seed);
        var solver = new Mock<IBoardSolver>();
        solver.Setup(s => s.Solve(It.IsAny<GameBoard>(), It.IsAny<int>())).Returns([]);

        CascadeResult result = Roller(_seed, health: new BoardHealth(solver.Object, 3, 10)).Cascade(board, [new(0, 0)]);

        result.HealthRerolls.Should().Be(BoardHealth.MaximumAttempts);
    }

    [Fact]
    public void ABoardThatTheNewBlockersLeaveShort_GetsThoseTilesBackPlain_WithinTheAttemptLimit()
    {
        // Every new tile spawns frozen, and the board holds its words only while nothing blocks it: rolling the new
        // faces again can never repair it, so the new tiles must come back plain.
        ArcadeBoard board = ArcadeBoardFactory.Deal(GameMode.Standard, _seed);
        var solver = new Mock<IBoardSolver>();
        solver.Setup(s => s.Solve(It.IsAny<GameBoard>(), It.IsAny<int>()))
            .Returns(() => board.Tiles.Any(tile => !tile.IsSelectable) ? [] : ["ONE", "TWO", "THREE"]);
        CascadeRoller roller = Roller(_seed, spawns: [new(FrozenModifier.ModifierId, 1.0, 16, 2)], health: new BoardHealth(solver.Object, 3, 3));

        CascadeResult result = roller.Cascade(board, [new(1, 1), new(1, 2), new(2, 2)]);

        result.HealthRerolls.Should().BeLessThan(BoardHealth.MaximumAttempts, "the board recovered within the attempt limit");
        board.Tiles.Should().OnlyContain(tile => tile.IsSelectable, "the new frozen tiles came back plain");
        board.Tiles.Select(tile => tile.Die).Should().BeEquivalentTo(Enumerable.Range(0, 16));
    }

    [Fact]
    public void ABoardThatTheNewFacesLeaveShort_KeepsItsNewBlockers_WhenRollingTheFacesAgainRepairsIt()
    {
        // The first health roll only rolls the new faces again; a board that this repairs keeps its new ice.
        ArcadeBoard board = ArcadeBoardFactory.Deal(GameMode.Standard, _seed);
        var solver = new Mock<IBoardSolver>();
        int calls = 0;
        solver.Setup(s => s.Solve(It.IsAny<GameBoard>(), It.IsAny<int>())).Returns(() => ++calls < 2 ? ["ONE"] : ["ONE", "TWO", "THREE"]);
        CascadeRoller roller = Roller(_seed, spawns: [new(FrozenModifier.ModifierId, 1.0, 16, 2)], health: new BoardHealth(solver.Object, 3, 3));

        CascadeResult result = roller.Cascade(board, [new(1, 1), new(1, 2), new(2, 2)]);

        result.HealthRerolls.Should().Be(1);
        board.Count(FrozenModifier.ModifierId).Should().Be(3, "the three new tiles keep their ice");
    }

    [Fact]
    public void ABurstOffTheBoardOrTwice_IsRefused_AndNoBurstDoesNothing()
    {
        ArcadeBoard board = ArcadeBoardFactory.Deal(GameMode.Standard, _seed);
        CascadeRoller roller = Roller(_seed);

        FluentActions.Invoking(() => roller.Cascade(board, [new(0, 0), new(0, 0)])).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => roller.Cascade(board, [new(4, 0)])).Should().Throw<ArgumentException>();
        roller.Cascade(board, []).Should().BeSameAs(CascadeResult.None);
        board.Tiles.Select(tile => tile.Face).Should().Equal(_deal42);
    }

    private static CascadeRoller Roller(BoardSeed seed, IReadOnlyList<ModifierSpawn>? spawns = null, BoardHealth? health = null, int nextTileId = 16) =>
        new(ArcadeSeeds.Open(seed, ArcadeSeeds.RerollStream), ArcadeSeeds.Open(seed, ArcadeSeeds.SpawnStream), spawns ?? [], ModifierCatalog.Default, health ?? BoardHealth.Any, nextTileId);
}
