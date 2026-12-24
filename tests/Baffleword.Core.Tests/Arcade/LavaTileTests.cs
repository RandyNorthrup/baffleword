// <copyright file="LavaTileTests.cs" company="Randy Northrup">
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
/// Lava can't be traced and every 6 s sets a random plain neighbor burning, which turns to Ash 2 s later; a
/// valid word next to lava cools it to a plain tile; Ash can't be traced, and crumbles (bursting with the word and
/// replaced in its cascade) when a valid word uses a neighbor; a Fire Opal multiplies its word by 3, by 6 with a Gold.
/// The board is seed 42's deal, T P S W / V A N E / I N N E / U P M D, the lava on T.
/// </summary>
public sealed class LavaTileTests
{
    [Fact]
    public void Lava_CantBeTraced()
    {
        (ArcadeSession session, _) = Session("TAV");

        session.Submit(ArcadeSessionTests.Path((0, 0), (1, 1), (1, 0))).Status.Should().Be(ArcadeWordStatus.Rejected);
        session.Board.CanTrace(new TilePosition(0, 0)).Should().BeFalse();
    }

    [Fact]
    public void Every6s_ItSetsAPlainNeighbourBurning_WhichTurnsToAsh2sLater()
    {
        (ArcadeSession session, _) = Session();

        List<AppliedModifierEffect> sixSeconds = BombTileTests.Play(session, TimeSpan.FromSeconds(6.02));
        TilePosition burnt = sixSeconds.Select(effect => effect.Effect).OfType<PlaceModifierEffect>().Single().Position;
        bool burning = session.Board.TileAt(burnt).Has(BurningModifier.ModifierId);
        BombTileTests.Play(session, TimeSpan.FromSeconds(2.02));

        session.Board.NeighborsOf(new TilePosition(0, 0)).Should().Contain(burnt);
        burning.Should().BeTrue("the neighbor burns first");
        session.Board.TileAt(burnt).Has(AshModifier.ModifierId).Should().BeTrue("and turns to Ash 2 s later");
        session.Board.CanTrace(burnt).Should().BeFalse("Ash can't be traced");
        session.Board.TileAt(new TilePosition(0, 0)).Has(LavaModifier.ModifierId).Should().BeTrue("the lava is still there");
    }

    [Fact]
    public void AWordNextToLava_CoolsItToAPlainTile()
    {
        (ArcadeSession session, _) = Session("PAV");
        int lava = session.Board.TileAt(new TilePosition(0, 0)).Id;

        ArcadeWordResult result = session.Submit(ArcadeSessionTests.Path((0, 1), (1, 1), (1, 0)));

        result.Effects.Select(effect => effect.Effect).Should().Equal(new ClearModifierEffect(new TilePosition(0, 0)));
        ArcadeTile cooled = session.Board.Tiles.Single(tile => tile.Id == lava);
        cooled.Modifier.Should().BeNull();
        cooled.Face.Should().Be("T", "the lava kept its letter");
    }

    [Fact]
    public void Ash_CrumblesWhenAWordUsesANeighbour_BurstingWithTheWord()
    {
        (ArcadeSession session, TrieDictionaryProvider dictionary) = Session();
        BombTileTests.Play(session, TimeSpan.FromSeconds(8.1));
        TilePosition ash = session.Board.Positions.Single(square => session.Board.TileAt(square).Has(AshModifier.ModifierId));
        TilePosition[] run = RunTouching(session, ash);
        dictionary.LoadWords([ArcadeSessionTests.Letters(session, run)]);

        ArcadeWordResult result = session.Submit(run);

        result.Status.Should().Be(ArcadeWordStatus.Valid);
        result.Effects.Should().Contain(effect => effect.Applied && effect.ModifierId == AshModifier.ModifierId && effect.Effect.Equals(new BurstEffect(ash)));
        result.Cascade.Burst.Select(burst => burst.Position).Should().Contain(ash, "the Ash crumbles with the word and is replaced");
        session.Board.Count(AshModifier.ModifierId).Should().Be(0);
    }

    [Fact]
    public void AFireOpal_MultipliesItsWordBy3_AndBy6WithAGold()
    {
        var scoring = new ArcadeScoring(GameMode.Standard);
        ArcadeTile plain = new() { Id = 0, Die = 0, Face = "A" };
        ArcadeTile opal = plain with { Modifier = new FireOpalModifier() };
        ArcadeTile gold = plain with { Modifier = new GoldModifier() };

        // JUMP: 100 base + 180 rarity = 280.
        scoring.Score("JUMP", [plain, opal], 100, 1).Total.Should().Be(840, "a Fire Opal triples the word");
        scoring.Score("JUMP", [opal, gold], 100, 1).Total.Should().Be(1680, "with a Gold, ×6");
    }

    // A straight run of three traceable tiles, one of them beside the square, none on it.
    private static TilePosition[] RunTouching(ArcadeSession session, TilePosition square)
    {
        IEnumerable<TilePosition[]> runs = Enumerable.Range(0, 4).SelectMany(row => Enumerable.Range(0, 2).Select(column => ArcadeSessionTests.Path((row, column), (row, column + 1), (row, column + 2))))
            .Concat(Enumerable.Range(0, 4).SelectMany(column => Enumerable.Range(0, 2).Select(row => ArcadeSessionTests.Path((row, column), (row + 1, column), (row + 2, column)))));
        return runs.First(run => run.All(tile => session.Board.CanTrace(tile) && !session.Board.TileAt(tile).IsWildcard)
            && run.Any(tile => tile.IsAdjacentTo(square)) && !run.Contains(square));
    }

    private static (ArcadeSession Session, TrieDictionaryProvider Dictionary) Session(params string[] words)
    {
        var dictionary = new TrieDictionaryProvider();
        dictionary.LoadWords(words);
        ArcadeSessionRules rules = ArcadeSessionTests.Level(timer: 60, spawns: [new(LavaModifier.ModifierId, 1.0, 1)]);
        return (new ArcadeSession(rules, new BoardSeed(42), dictionary, new BoardSolver(dictionary, NullLogger<BoardSolver>.Instance)), dictionary);
    }
}
