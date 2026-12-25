// <copyright file="VineTileTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Baffleword.Core.Dictionary;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// An overgrown tile can't be traced and spreads to a plain neighbor every 8 s, drawn on the
/// session's spread stream and never past its cap; a valid word next to it cuts it; Shears cut every vine and are
/// refused, and kept, when there are none. A spread that blocks a tile puts the lit hint out. The golden spread on seed
/// 42 is the independent port's: the first "ARCSPRED" double, 0.7248961424066234, picks the third of (0,0)'s plain
/// neighbors (0,1), (1,0) and (1,1). The board is seed 42's deal, T P S W / V A N E / I N N E / U P M D.
/// </summary>
public sealed class VineTileTests
{
    private static readonly ConsumableDefinition _shears = ArcadeCatalog.Default.Economy.Consumables.Single(item => item.Kind == ConsumableKind.CutVines);

    [Fact]
    public void AVine_CantBeTraced()
    {
        ArcadeSession session = Session(maximum: 1, "TAN");

        session.Submit(ArcadeSessionTests.Path((0, 0), (1, 1), (1, 2))).Status.Should().Be(ArcadeWordStatus.Rejected);
    }

    [Fact]
    public void AVine_SpreadsAfterItsInterval_ToTheNeighbourTheSpreadStreamPicks()
    {
        ArcadeSession session = Session(maximum: 1);

        ArcadeTick before = session.Advance(TimeSpan.FromSeconds(7.9));
        ArcadeTick tick = session.Advance(TimeSpan.FromSeconds(0.2));

        before.Effects.Should().BeEmpty("the vine waits its 8 seconds");
        tick.Effects.Select(effect => effect.Effect).Should().Equal(
            new PlaceModifierEffect(new TilePosition(1, 1), VineModifier.ModifierId),
            new SetModifierStateEffect(new TilePosition(0, 0), new ModifierState(0, TimeSpan.FromSeconds(0.1))));
        session.Board.TileAt(new TilePosition(1, 1)).Has(VineModifier.ModifierId).Should().BeTrue();
        session.Board.Count(VineModifier.ModifierId).Should().Be(2);
    }

    [Fact]
    public void TheSameSeedAndMoves_SpreadTheSameWay()
    {
        static string?[] Play()
        {
            ArcadeSession session = Session(maximum: 1);
            for (int i = 0; i < 40; i++)
            {
                session.Advance(TimeSpan.FromSeconds(1));
            }

            return [.. session.Board.Tiles.Select(tile => tile.Modifier?.Id)];
        }

        Play().Should().Equal(Play());
    }

    [Fact]
    public void Vines_NeverSpreadPastTheirShareOfTheBoard()
    {
        ArcadeSession session = Session(maximum: 1, share: 0.125);

        for (int i = 0; i < 60; i++)
        {
            session.Advance(TimeSpan.FromSeconds(1));
        }

        session.Board.Count(VineModifier.ModifierId).Should().Be(2, "an eighth of 16 tiles is 2");
    }

    [Fact]
    public void AWordNextToAVine_CutsItBack_ToAPlainTile()
    {
        ArcadeSession session = Session(maximum: 1, "ANE");

        ArcadeWordResult result = session.Submit(ArcadeSessionTests.Path((1, 1), (1, 2), (1, 3)));

        result.Effects.Should().ContainSingle().Which.Should().Be(
            new AppliedModifierEffect(new TilePosition(0, 0), VineModifier.ModifierId, ModifierTrigger.NeighborUsed, new ClearModifierEffect(new TilePosition(0, 0)), Applied: true)
            {
                TileId = session.Board.TileAt(new TilePosition(0, 0)).Id,
            });
        session.Board.TileAt(new TilePosition(0, 0)).IsSelectable.Should().BeTrue();
        session.Board.TileAt(new TilePosition(0, 0)).Face.Should().Be("T");
    }

    [Fact]
    public void Shears_CutEveryVine_AndWithNoneAreRefusedAndKept()
    {
        ArcadeSession session = Session(maximum: 3);

        ConsumableUse use = ConsumableEffects.Apply(session, _shears);
        ConsumableUse again = ConsumableEffects.Apply(session, _shears);

        use.Status.Should().Be(ConsumableUseStatus.Used);
        use.Cleared!.Squares.Should().HaveCount(3);
        session.Board.Count(VineModifier.ModifierId).Should().Be(0);
        again.Status.Should().Be(ConsumableUseStatus.NothingToClear);
    }

    [Fact]
    public void ASpreadThatBlocksATile_PutsTheLitHintOut()
    {
        ArcadeSession session = Session(maximum: 1, "TAN", "PAN", "SANE", "NINE", "PINE");
        session.LightHint().Should().NotBeNull();

        session.Advance(TimeSpan.FromSeconds(8.1));

        session.LitHint.Should().BeNull("the vine took a tile, so the lit path may no longer trace");
    }

    [Fact]
    public void AVineAtItsCap_ThatOnlyRestartsItsSpreadClock_LeavesTheLitHintLit()
    {
        // A sixteenth of the board: the one vine dealt is already at the cap, so its spread only restarts its clock.
        ArcadeSession session = Session(maximum: 1, share: 0.0625, "TAN", "PAN", "SANE", "NINE", "PINE");
        ArcadeHint? hint = session.LightHint();
        hint.Should().NotBeNull();

        ArcadeTick tick = session.Advance(TimeSpan.FromSeconds(8.1));

        tick.Effects.Should().Contain(effect => effect.Applied && effect.Effect is SetModifierStateEffect, "the vine's spread clock restarted");
        session.Board.Count(VineModifier.ModifierId).Should().Be(1, "the vine is at its cap");
        session.LitHint.Should().BeSameAs(hint, "a clock restart changes no letter and blocks no tile");
    }

    [Fact]
    public void ATickThatOnlyAddsTime_LeavesTheLitHintLit()
    {
        var dictionary = new TrieDictionaryProvider();
        dictionary.LoadWords(["PAN", "SANE"]);
        var modifiers = new ModifierCatalog([new TickingClock()]);
        ArcadeSessionRules rules = ArcadeSessionTests.Level(timer: 60, spawns: [new("test-ticking-clock", 1.0, 1)]);
        var session = new ArcadeSession(rules, new BoardSeed(42), dictionary, new BoardSolver(dictionary, NullLogger<BoardSolver>.Instance), modifiers);
        session.LightHint().Should().NotBeNull();

        ArcadeTick tick = session.Advance(TimeSpan.FromSeconds(1));

        tick.Effects.Should().NotBeEmpty();
        session.LitHint.Should().NotBeNull("time on the clock changes no letter and blocks no tile");
    }

    private static ArcadeSession Session(int maximum, params string[] words) => Session(maximum, share: 0.65, words);

    private static ArcadeSession Session(int maximum, double share, params string[] words)
    {
        var dictionary = new TrieDictionaryProvider();
        dictionary.LoadWords(words);
        ArcadeTuning tuning = ArcadeTuning.Shipped with { Tiles = ArcadeTuning.Shipped.Tiles with { VineMaximumShare = share } };
        ArcadeSessionRules rules = ArcadeSessionTests.Level(timer: 300, spawns: [new(VineModifier.ModifierId, 1.0, maximum)]) with { Tuning = tuning };
        return new ArcadeSession(rules, new BoardSeed(42), dictionary, new BoardSolver(dictionary, NullLogger<BoardSolver>.Instance));
    }

    // Puts a second on the clock at every tick, changing nothing on the board.
    private sealed class TickingClock() : TileModifier("test-ticking-clock", ModifierKind.Bonus)
    {
        public override IReadOnlyList<ModifierEffect> OnTick(ModifierContext context, TimeSpan elapsed) => [new TimeChangeEffect(TimeSpan.FromSeconds(1))];
    }
}
