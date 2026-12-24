// <copyright file="TileModifierHookTests.cs" company="Randy Northrup">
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
/// The tile-modifier framework the tiles plug into. A session calls each hook at its moment (used, a
/// neighbor used, play time passing), applies the effects the hooks return in order (time, score, coins, placing,
/// clearing and changing modifiers, turning a die), refuses effects that can't apply, and honors a modifier that
/// blocks tracing or keeps its tile on the board; once the clock is out, nothing a tick sets off applies. Test
/// modifiers stand in for the content. The board is seed 42's deal:
/// T P S W / V A N E / I N N E / U P M D; spawn tables with a chance of 1 put the modifiers on the first squares.
/// </summary>
public sealed class TileModifierHookTests
{
    private static readonly ModifierCatalog _modifiers = new(
        [new BountyModifier(), new WatcherModifier(), new ThawModifier(), new CreeperModifier(), new StickyModifier(), new ReviverModifier(), new FuseModifier(), new GoldModifier()]);

    [Fact]
    public void AUsedTilesModifier_AddsTimeScoreAndCoins()
    {
        (ArcadeSession session, _) = Session([new("test-bounty", 1.0, 1)], "TAN");

        ArcadeWordResult result = session.Submit(Path((0, 0), (1, 1), (1, 2)));

        result.TimeAdded.Should().Be(TimeSpan.FromSeconds(5));
        session.Timer.Remaining.Should().Be(TimeSpan.FromSeconds(65));
        session.Score.Should().Be(result.Score!.Total + 50);
        session.CoinsEarned.Should().Be(3);
        result.Effects.Should().AllSatisfy(effect => effect.Should().Match<AppliedModifierEffect>(e => e.Applied && e.Trigger == ModifierTrigger.Used && e.Source == new TilePosition(0, 0)));
        result.Effects.Select(effect => effect.Effect).Should().Equal(new TimeChangeEffect(TimeSpan.FromSeconds(5)), new ScoreBonusEffect(50), new CoinsEffect(3));
    }

    [Fact]
    public void Hooks_RunUsedTilesFirst_ThenNeighbours()
    {
        (ArcadeSession session, _) = Session([new("test-bounty", 1.0, 1), new("test-watcher", 1.0, 1)], "TAN");

        ArcadeWordResult result = session.Submit(Path((0, 0), (1, 1), (1, 2)));

        result.Effects.Select(effect => (effect.Trigger, effect.ModifierId)).Should().Equal(
            (ModifierTrigger.Used, "test-bounty"),
            (ModifierTrigger.Used, "test-bounty"),
            (ModifierTrigger.Used, "test-bounty"),
            (ModifierTrigger.NeighborUsed, "test-watcher"),
            (ModifierTrigger.NeighborUsed, "test-watcher"),
            (ModifierTrigger.NeighborUsed, "test-watcher"));
    }

    [Fact]
    public void ANeighboursModifier_ChangesItsState_AndTurnsItsDie_ButNotToAFaceTheDieLacks()
    {
        (ArcadeSession session, _) = Session([new("test-watcher", 1.0, 1)], "PAN");

        ArcadeWordResult result = session.Submit(Path((0, 1), (1, 1), (1, 2)));

        ArcadeTile watcher = session.Board.TileAt(new TilePosition(0, 0));
        watcher.ModifierState.Charges.Should().Be(1);
        watcher.Face.Should().Be("E", "die 13 (E L R T T Y) turned from its T to its first other face");
        result.Effects.Select(effect => effect.Applied).Should().Equal(true, true, false);
        result.Effects[2].Effect.Should().Be(new ChangeFaceEffect(new TilePosition(0, 0), "ZZ"));
        result.Effects[2].Effect.Square.Should().Be(new TilePosition(0, 0));
    }

    [Fact]
    public void ATileThatBlocksTracing_RefusesPaths_UntilANeighbouringWordClearsIt()
    {
        (ArcadeSession session, _) = Session([new("test-thaw", 1.0, 1)], "TAP", "PAN");

        session.Submit(Path((0, 0), (1, 1), (0, 1))).Status.Should().Be(ArcadeWordStatus.Rejected, "the frozen T can't be traced");
        ArcadeWordResult thaw = session.Submit(Path((0, 1), (1, 1), (1, 2)));

        thaw.Effects.Should().ContainSingle().Which.Effect.Should().Be(new ClearModifierEffect(new TilePosition(0, 0)));
        session.Board.TileAt(new TilePosition(0, 0)).Modifier.Should().BeNull();
        session.Board.TileAt(new TilePosition(0, 0)).IsSelectable.Should().BeTrue();
    }

    [Fact]
    public void AsPlayTimePasses_ModifiersTick_AndSpread_ButANewModifierWaitsForTheNextTick()
    {
        (ArcadeSession session, _) = Session([new("test-creeper", 1.0, 1)]);

        session.Advance(TimeSpan.FromSeconds(0.5)).Effects.Should().BeEmpty();
        ArcadeTick spread = session.Advance(TimeSpan.FromSeconds(0.6));

        spread.Effects.Select(effect => (effect.Effect, effect.Applied)).Should().Equal(
            (new SetModifierStateEffect(new TilePosition(0, 0), new ModifierState(1, TimeSpan.FromSeconds(1.1))), true),
            (new PlaceModifierEffect(new TilePosition(0, 1), "test-creeper"), true),
            (new PlaceModifierEffect(new TilePosition(0, 0), "test-creeper"), false),
            (new PlaceModifierEffect(new TilePosition(9, 9), "test-creeper"), false));
        session.Board.TileAt(new TilePosition(0, 1)).Has("test-creeper").Should().BeTrue();
        session.Board.TileAt(new TilePosition(0, 1)).ModifierState.Elapsed.Should().Be(TimeSpan.Zero, "a modifier placed during a tick ticks from the next one");
        session.Board.TileAt(new TilePosition(0, 0)).ModifierState.Elapsed.Should().Be(TimeSpan.FromSeconds(1.1));
    }

    [Fact]
    public void AStepPastTheEndOfTheClock_AgesModifiersOnlyUntilItRanOut_AndNoTickCanReviveTheSession()
    {
        (ArcadeSession session, _) = Session([new("test-reviver", 1.0, 1)], timer: 3);
        session.Advance(TimeSpan.FromSeconds(1)).Effects.Should().ContainSingle().Which.Applied.Should().BeTrue("while the clock runs, the tile's tick adds its time");
        session.Timer.Remaining.Should().Be(TimeSpan.FromSeconds(7));

        ArcadeTick tick = session.Advance(TimeSpan.FromSeconds(60));

        tick.TimeUp.Should().BeTrue("a tick after the clock ran out can't put time back on it");
        tick.Effects.Should().BeEmpty();
        session.IsOver.Should().BeTrue();
        session.Timer.Remaining.Should().Be(TimeSpan.Zero);
        session.Board.TileAt(new TilePosition(0, 0)).ModifierState.Elapsed.Should().Be(TimeSpan.FromSeconds(8), "1 s, then the 7 s the clock had left");
        session.Advance(TimeSpan.FromSeconds(1)).Should().BeSameAs(ArcadeTick.Quiet);
    }

    [Fact]
    public void ATickThatRunsTheClockOut_EndsTheSession_ThoughATileAfterItWouldAddTime()
    {
        (ArcadeSession session, _) = Session([new("test-fuse", 1.0, 1), new("test-reviver", 1.0, 1)], timer: 60);

        ArcadeTick tick = session.Advance(TimeSpan.FromSeconds(1));

        tick.TimeUp.Should().BeTrue();
        tick.Effects.Select(effect => (effect.ModifierId, effect.Applied)).Should().Equal(("test-fuse", true));
        session.Timer.Remaining.Should().Be(TimeSpan.Zero);
        session.Board.TileAt(new TilePosition(0, 1)).ModifierState.Elapsed.Should().Be(TimeSpan.FromSeconds(1), "the tile after the fuse still aged by the step");
    }

    [Fact]
    public void ATileWhoseModifierStays_DoesNotBurst_SoItsWordCantBeFoundAgain()
    {
        (ArcadeSession session, _) = Session([new("test-sticky", 1.0, 16)], "PAN");
        int[] ids = [.. session.Board.Tiles.Select(tile => tile.Id)];

        ArcadeWordResult first = session.Submit(Path((0, 1), (1, 1), (1, 2)));

        first.Cascade.Should().BeSameAs(CascadeResult.None, "every tile of the word stays");
        session.Board.Tiles.Select(tile => tile.Id).Should().Equal(ids);
        session.Board.TileAt(new TilePosition(1, 1)).ModifierState.Charges.Should().Be(1);
        session.Submit(Path((0, 1), (1, 1), (1, 2))).Status.Should().Be(ArcadeWordStatus.AlreadyFound);
    }

    [Fact]
    public void AnUnknownModifier_CantBePlaced_AndAModifierCatalogRefusesDuplicates()
    {
        FluentActions.Invoking(() => new ModifierCatalog([new GoldModifier(), new GoldModifier()])).Should().Throw<ArgumentException>();
        _modifiers.TryGet("nothing", out _).Should().BeFalse();
        FluentActions.Invoking(() => _modifiers.Get("nothing")).Should().Throw<KeyNotFoundException>();
        ModifierCatalog.Default.All.Select(modifier => modifier.Id).Should().Equal(
            [
                GoldModifier.ModifierId,
                WildcardModifier.ModifierId,
                ClockModifier.ModifierId,
                CoinModifier.ModifierId,
                GemModifier.ModifierId,
                FrozenModifier.ModifierId,
                VineModifier.ModifierId,
                BombModifier.ModifierId,
                LavaModifier.ModifierId,
                BurningModifier.ModifierId,
                AshModifier.ModifierId,
                FireOpalModifier.ModifierId,
                PearlModifier.ModifierId,
                LightningModifier.ModifierId,
                StunnedModifier.ModifierId,
                SpinnerModifier.ModifierId,
                FadingModifier.ModifierId,
                LockedModifier.ModifierId,
                HoleModifier.ModifierId,
                FlamingModifier.ModifierId,
                .. CampaignTile.All.Select(tile => tile.Id),
                .. AdventureTile.All.Select(tile => tile.Id)
            ],
            "every playable modifier must be registered");
    }

    private static (ArcadeSession Session, TrieDictionaryProvider Dictionary) Session(IReadOnlyList<ModifierSpawn> spawns, params string[] words) =>
        Session(spawns, 60, words);

    private static (ArcadeSession Session, TrieDictionaryProvider Dictionary) Session(IReadOnlyList<ModifierSpawn> spawns, int timer, params string[] words)
    {
        var dictionary = new TrieDictionaryProvider();
        dictionary.LoadWords(words);
        ArcadeSessionRules rules = ArcadeSessionTests.Level(timer: timer, spawns: spawns);
        return (new ArcadeSession(rules, new BoardSeed(42), dictionary, new BoardSolver(dictionary, NullLogger<BoardSolver>.Instance), _modifiers), dictionary);
    }

    private static TilePosition[] Path(params (int Row, int Column)[] squares) => ArcadeSessionTests.Path(squares);

    private sealed class BountyModifier() : TileModifier("test-bounty", ModifierKind.Bonus)
    {
        public override IReadOnlyList<ModifierEffect> OnUsed(ModifierContext context) =>
            [new TimeChangeEffect(TimeSpan.FromSeconds(5)), new ScoreBonusEffect(50), new CoinsEffect(3)];
    }

    private sealed class WatcherModifier() : TileModifier("test-watcher", ModifierKind.Hazard)
    {
        public override IReadOnlyList<ModifierEffect> OnNeighborUsed(ModifierContext context)
        {
            string next = context.Board.Dice[context.Tile.Die].Faces.First(face => face.Length > 0 && face != context.Tile.Face);
            return
            [
                new SetModifierStateEffect(context.Position, context.Tile.ModifierState with { Charges = context.Tile.ModifierState.Charges + 1 }),
                new ChangeFaceEffect(context.Position, next),
                new ChangeFaceEffect(context.Position, "ZZ"),
            ];
        }
    }

    private sealed class ThawModifier() : TileModifier("test-thaw", ModifierKind.Hazard)
    {
        public override bool BlocksSelection(ModifierState state) => true;

        public override IReadOnlyList<ModifierEffect> OnNeighborUsed(ModifierContext context) => [new ClearModifierEffect(context.Position)];
    }

    private sealed class CreeperModifier() : TileModifier("test-creeper", ModifierKind.Hazard)
    {
        public override IReadOnlyList<ModifierEffect> OnTick(ModifierContext context, TimeSpan elapsed)
        {
            ModifierState state = context.Tile.ModifierState;
            if (state.Elapsed < TimeSpan.FromSeconds(1) || state.Charges > 0)
            {
                return [];
            }

            return
            [
                new SetModifierStateEffect(context.Position, state with { Charges = 1 }),
                new PlaceModifierEffect(context.Position with { Column = context.Position.Column + 1 }, Id),
                new PlaceModifierEffect(context.Position, Id),
                new PlaceModifierEffect(new TilePosition(9, 9), Id),
            ];
        }
    }

    // Puts 5 s on the clock at every tick.
    private sealed class ReviverModifier() : TileModifier("test-reviver", ModifierKind.Bonus)
    {
        public override IReadOnlyList<ModifierEffect> OnTick(ModifierContext context, TimeSpan elapsed) => [new TimeChangeEffect(TimeSpan.FromSeconds(5))];
    }

    // Takes all the time off the clock at its first tick.
    private sealed class FuseModifier() : TileModifier("test-fuse", ModifierKind.Hazard)
    {
        public override IReadOnlyList<ModifierEffect> OnTick(ModifierContext context, TimeSpan elapsed) => [new TimeChangeEffect(TimeSpan.FromHours(-1))];
    }

    private sealed class StickyModifier() : TileModifier("test-sticky", ModifierKind.Hazard)
    {
        public override ModifierState InitialState => new(2, TimeSpan.Zero);

        public override bool StaysWhenUsed(ModifierState state) => state.Charges > 0;

        public override IReadOnlyList<ModifierEffect> OnUsed(ModifierContext context) =>
            [new SetModifierStateEffect(context.Position, context.Tile.ModifierState with { Charges = context.Tile.ModifierState.Charges - 1 })];
    }
}
