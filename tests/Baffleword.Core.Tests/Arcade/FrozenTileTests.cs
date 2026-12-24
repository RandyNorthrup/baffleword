// <copyright file="FrozenTileTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Baffleword.Core.Dictionary;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// A frozen tile can't be traced; each valid word that uses a tile next to it takes one layer off, and the
/// last layer shatters and frees the tile with its letter; Torch melts every frozen tile at once and is refused, and
/// kept, when there is no ice. A spawn table's charges give the ice its layers: the golden spawns on seed 42 are the
/// independent port's (frozen ×3 on squares 1 and 5, a Gem on square 3). The board is seed 42's deal,
/// T P S W / V A N E / I N N E / U P M D.
/// </summary>
public sealed class FrozenTileTests
{
    private static readonly ConsumableDefinition _torch = ArcadeCatalog.Default.Economy.Consumables.Single(item => item.Kind == ConsumableKind.MeltIce);

    [Fact]
    public void ASpawnTablesCharges_GiveTheIceItsLayers_OnTheGoldenSquares()
    {
        ArcadeBoard board = ArcadeBoardFactory.Deal(GameMode.Standard, new BoardSeed(42));
        var roller = new CascadeRoller(
            ArcadeSeeds.Open(new BoardSeed(42), ArcadeSeeds.RerollStream),
            ArcadeSeeds.Open(new BoardSeed(42), ArcadeSeeds.SpawnStream),
            [new(FrozenModifier.ModifierId, 0.5, 2, Charges: 3), new(GemModifier.ModifierId, 0.25, 1)],
            ModifierCatalog.Default,
            new BoardHealth(new BoardSolver(new TrieDictionaryProvider(), NullLogger<BoardSolver>.Instance), 3, 0),
            16);

        roller.Spawn(board, [.. board.Positions]);

        board.Tiles.Select(tile => (tile.Modifier?.Id, tile.ModifierState.Charges)).Take(5).Should().Equal(
            ("frozen", 3), (null, 0), ("gem", 0), (null, 0), ("frozen", 3));
        board.Tiles.Skip(5).Should().AllSatisfy(tile => tile.Modifier.Should().BeNull());
    }

    [Fact]
    public void AFrozenTile_CantBeTraced()
    {
        (ArcadeSession session, _) = Session(layers: 1, "TAN");

        ArcadeWordResult result = session.Submit(ArcadeSessionTests.Path((0, 0), (1, 1), (1, 2)));

        result.Status.Should().Be(ArcadeWordStatus.Rejected);
        session.Board.TileAt(new TilePosition(0, 0)).IsSelectable.Should().BeFalse();
    }

    [Fact]
    public void AWordNextToIt_TakesOneLayerOff_AndKeepsTheIce()
    {
        (ArcadeSession session, _) = Session(layers: 2, "ANE");

        ArcadeWordResult result = session.Submit(ArcadeSessionTests.Path((1, 1), (1, 2), (1, 3)));

        result.Effects.Should().ContainSingle().Which.Should().Match<AppliedModifierEffect>(effect =>
            effect.Applied && effect.Trigger == ModifierTrigger.NeighborUsed && effect.ModifierId == FrozenModifier.ModifierId
            && effect.Effect.Equals(new SetModifierStateEffect(new TilePosition(0, 0), new ModifierState(1, TimeSpan.Zero))));
        ArcadeTile ice = session.Board.TileAt(new TilePosition(0, 0));
        ice.Has(FrozenModifier.ModifierId).Should().BeTrue();
        ice.ModifierState.Charges.Should().Be(1);
        ice.IsSelectable.Should().BeFalse("ice with a layer left still can't be traced");
    }

    [Fact]
    public void TheLastLayer_Shatters_AndFreesTheTileWithItsLetter()
    {
        (ArcadeSession session, _) = Session(layers: 1, "ANE");

        ArcadeWordResult result = session.Submit(ArcadeSessionTests.Path((1, 1), (1, 2), (1, 3)));

        result.Effects.Select(effect => effect.Effect).Should().Equal(new ClearModifierEffect(new TilePosition(0, 0)));
        ArcadeTile freed = session.Board.TileAt(new TilePosition(0, 0));
        freed.Modifier.Should().BeNull();
        freed.Face.Should().Be("T", "the ice kept the letter under it");
        freed.IsSelectable.Should().BeTrue();
    }

    [Fact]
    public void OneWordTouchingTheIceTwice_StillTakesOnlyOneLayer()
    {
        (ArcadeSession session, _) = Session(layers: 3, "PAV");

        // P (0,1) and V (1,0) and A (1,1) all touch the ice on (0,0); it is one word, so one layer.
        ArcadeWordResult result = session.Submit(ArcadeSessionTests.Path((0, 1), (1, 1), (1, 0)));

        result.Status.Should().Be(ArcadeWordStatus.Valid);
        session.Board.Tiles.Single(tile => tile.Has(FrozenModifier.ModifierId)).ModifierState.Charges.Should().Be(2, "the ice fell a row, one layer lighter");
    }

    [Fact]
    public void Torch_MeltsEveryFrozenTileAtOnce_KeepingTheirLetters()
    {
        TrieDictionaryProvider dictionary = Words();
        ArcadeSessionRules rules = ArcadeSessionTests.Level(timer: 60, spawns: [new(FrozenModifier.ModifierId, 1.0, 3, Charges: 2)]);
        var session = new ArcadeSession(rules, new BoardSeed(42), dictionary, Solver(dictionary));

        ConsumableUse use = ConsumableEffects.Apply(session, _torch);

        use.Status.Should().Be(ConsumableUseStatus.Used);
        use.Cleared!.Squares.Should().Equal(new TilePosition(0, 0), new TilePosition(0, 1), new TilePosition(0, 2));
        use.Cleared.Charges.Should().Be(6, "three tiles of two layers melted");
        session.Board.Tiles.Should().AllSatisfy(tile => tile.Modifier.Should().BeNull());
        session.Board.Tiles.Take(3).Select(tile => tile.Face).Should().Equal("T", "P", "S");
    }

    [Fact]
    public void Torch_WithNoIce_IsRefused_AndKept()
    {
        TrieDictionaryProvider dictionary = Words();
        var session = new ArcadeSession(ArcadeSessionTests.Level(timer: 60), new BoardSeed(42), dictionary, Solver(dictionary));

        ConsumableUse use = ConsumableEffects.Apply(session, _torch);

        use.Status.Should().Be(ConsumableUseStatus.NothingToClear);
        use.IsUsed.Should().BeFalse("a consumable that would do nothing is kept");
    }

    private static (ArcadeSession Session, TrieDictionaryProvider Dictionary) Session(int layers, params string[] words)
    {
        TrieDictionaryProvider dictionary = Words(words);
        ArcadeSessionRules rules = ArcadeSessionTests.Level(timer: 60, spawns: [new(FrozenModifier.ModifierId, 1.0, 1, Charges: layers)]);
        return (new ArcadeSession(rules, new BoardSeed(42), dictionary, Solver(dictionary)), dictionary);
    }

    private static TrieDictionaryProvider Words(params string[] words)
    {
        var dictionary = new TrieDictionaryProvider();
        dictionary.LoadWords(words);
        return dictionary;
    }

    private static BoardSolver Solver(TrieDictionaryProvider dictionary) => new(dictionary, NullLogger<BoardSolver>.Instance);
}
