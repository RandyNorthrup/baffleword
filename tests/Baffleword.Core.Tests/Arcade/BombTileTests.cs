// <copyright file="BombTileTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Achievements;
using Baffleword.Core.Arcade;
using Baffleword.Core.Dictionary;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// A bomb's fuse counts down 10 s on its tile; used in a valid word in time it is defused, and its plain
/// neighbors burst with the word for 200 points; at zero it explodes, taking 5 s off the clock and turning its tile and
/// its neighbors to other faces of their dice, and a bomb in the blast goes off 0.3 s later, one further along the
/// chain (and only then: a long step never sets off the whole chain at once); in its last 3 s the fuse runs short;
/// Defuse disarms every bomb and is refused, and kept, with none. The board is seed 42's deal,
/// T P S W / V A N E / I N N E / U P M D; a spawn chance of 1 puts the bombs on the first squares.
/// </summary>
public sealed class BombTileTests
{
    private static readonly ConsumableDefinition _defuse = ArcadeCatalog.Default.Economy.Consumables.Single(item => item.Kind == ConsumableKind.DefuseBombs);
    private static readonly TimeSpan _tick = TimeSpan.FromMilliseconds(50);

    [Fact]
    public void AWordInTime_DefusesTheBomb_AndItsPlainNeighboursBurstWithTheWordFor200Points()
    {
        (ArcadeSession session, _) = Session(bombs: 1, "TAV");
        session.Advance(TimeSpan.FromSeconds(4));
        int bomb = session.Board.TileAt(new TilePosition(0, 0)).Id;

        ArcadeWordResult result = session.Submit(ArcadeSessionTests.Path((0, 0), (1, 1), (1, 0)));

        result.Effects.Select(effect => effect.Effect).Should().Equal(
            new BombDefusedEffect(new TilePosition(0, 0), CloseCall: false),
            new ScoreBonusEffect(200),
            new BurstEffect(new TilePosition(0, 1)));
        result.Cascade.Burst.Select(burst => burst.Position).Should().BeEquivalentTo(
            ArcadeSessionTests.Path((0, 0), (1, 1), (1, 0), (0, 1)), "the bomb's plain neighbor P bursts with the word");
        session.Score.Should().Be(result.Score!.Total + 200);
        session.Board.Tiles.Should().NotContain(tile => tile.Id == bomb, "the defused bomb burst with the word");
    }

    [Fact]
    public void ABombDefusedWithUnderASecondLeft_IsACloseCall()
    {
        (ArcadeSession session, _) = Session(bombs: 1, "TAV");
        Play(session, TimeSpan.FromSeconds(9.5));

        ArcadeWordResult result = session.Submit(ArcadeSessionTests.Path((0, 0), (1, 1), (1, 0)));

        result.Effects.Select(effect => effect.Effect).OfType<BombDefusedEffect>().Single().CloseCall.Should().BeTrue();
        ArcadeEvents.ForEffects(result.Effects).Should().Contain([new ArcadeCounterEvent(ArcadeEvents.BombsDefused, CounterKind.Total, 1), new ArcadeCounterEvent(ArcadeEvents.BombCloseCalls, CounterKind.Total, 1)]);
    }

    [Fact]
    public void AtZero_ItExplodes_TakingFiveSeconds_AndTurningItsTileAndNeighboursToOtherFaces()
    {
        (ArcadeSession session, _) = Session(bombs: 1);
        string[] before = [.. session.Board.Tiles.Select(tile => tile.Face)];

        List<AppliedModifierEffect> effects = Play(session, TimeSpan.FromSeconds(10.05));

        effects.Select(effect => effect.Effect).OfType<BombExplodedEffect>().Should().ContainSingle().Which.Should().Be(new BombExplodedEffect(new TilePosition(0, 0), 1));
        session.Timer.Remaining.Should().BeCloseTo(TimeSpan.FromSeconds(60 - 10.05 - 5), TimeSpan.FromMilliseconds(1), "the blast took 5 s off the clock");
        session.Board.Count(BombModifier.ModifierId).Should().Be(0);
        session.Explosions.Should().Be(1);
        foreach (TilePosition square in ArcadeSessionTests.Path((0, 0), (0, 1), (1, 0), (1, 1)))
        {
            ArcadeTile tile = session.Board.TileAt(square);
            tile.Face.Should().NotBe(before[(square.Row * 4) + square.Column], $"{square} turned");
            session.Board.Dice[tile.Die].Faces.Should().Contain(tile.Face, "a turned tile shows another face of its own die");
        }

        session.Board.TileAt(new TilePosition(2, 2)).Face.Should().Be(before[10], "tiles outside the blast keep their faces");
    }

    [Fact]
    public void ABombInTheBlast_GoesOffAMomentLater_OneFurtherAlongTheChain_AndThreeMakeAChainReaction()
    {
        ArcadeSession session = ChainOfThree();
        TilePosition next = new(0, 1);

        var blasts = new List<(TimeSpan At, BombExplodedEffect Bomb)>();
        var effects = new List<AppliedModifierEffect>();
        TimeSpan? nextFuse = null;
        for (int i = 0; i < 140; i++)
        {
            ArcadeTick tick = session.Advance(_tick);
            effects.AddRange(tick.Effects);
            blasts.AddRange(tick.Effects.Select(effect => effect.Effect).OfType<BombExplodedEffect>().Select(bomb => (session.Timer.Elapsed, bomb)));
            if (blasts.Count == 1 && nextFuse is null)
            {
                nextFuse = BombModifier.FuseLeft(session.Board.TileAt(next).ModifierState, session.Rules.Tuning.Tiles);
            }
        }

        blasts.Select(blast => blast.Bomb.ChainPosition).Should().Equal(1, 2, 3);
        nextFuse.Should().Be(TimeSpan.FromSeconds(0.3), "the bomb beside the blast has exactly the chain's delay left after that tick");
        blasts[1].At.Should().Be(blasts[0].At + TimeSpan.FromSeconds(0.3), "the next bomb went off 0.3 s after the blast");
        blasts[2].At.Should().Be(blasts[1].At + TimeSpan.FromSeconds(0.3));
        ArcadeEvents.ForEffects(effects).Should().Contain(new ArcadeCounterEvent(ArcadeEvents.ChainReactions, CounterKind.Total, 1));
    }

    [Fact]
    public void ALongStep_SetsOffOneBombOfAChainPerAdvance_TheChainsDelayApart()
    {
        // A stalled frame passes a long step at once; the bomb a blast sets off isn't aged by the same step, so the chain
        // still goes off a bomb at a time, 0.3 s of play apart, and never all at once.
        ArcadeSession session = ChainOfThree();
        session.Advance(TimeSpan.FromSeconds(9.8) - session.Timer.Elapsed);

        var perAdvance = new List<int>();
        var at = new List<TimeSpan>();
        for (int i = 0; i < 3; i++)
        {
            int went = session.Advance(TimeSpan.FromSeconds(0.3)).Effects.Count(effect => effect.Effect is BombExplodedEffect);
            perAdvance.Add(went);
            at.AddRange(Enumerable.Repeat(session.Timer.Elapsed, went));
        }

        perAdvance.Should().Equal(1, 1, 1);
        at.Should().Equal(TimeSpan.FromSeconds(10.1), TimeSpan.FromSeconds(10.4), TimeSpan.FromSeconds(10.7));
        session.Explosions.Should().Be(3);
    }

    [Theory]
    [InlineData(6.95, false)]
    [InlineData(7.0, true)]
    [InlineData(9.95, true)]
    public void InItsLast3s_ABombsFuseRunsShort(double elapsed, bool isShort)
    {
        // The fuse stays 10 s of play; its last 3 s burn faster on screen (the App plays the fuse's sheet faster).
        BombModifier.IsFuseShort(new ModifierState(0, TimeSpan.FromSeconds(elapsed)), ArcadeTuning.Shipped.Tiles).Should().Be(isShort);
    }

    [Fact]
    public void Defuse_DisarmsEveryBomb_AndWithNoneIsRefusedAndKept()
    {
        (ArcadeSession session, _) = Session(bombs: 2);
        (ArcadeSession calm, _) = Session(bombs: 0);

        ConsumableUse used = ConsumableEffects.Apply(session, _defuse);
        ConsumableUse refused = ConsumableEffects.Apply(calm, _defuse);

        used.Status.Should().Be(ConsumableUseStatus.Used);
        used.Cleared!.Squares.Should().Equal(new TilePosition(0, 0), new TilePosition(0, 1));
        session.Board.Count(BombModifier.ModifierId).Should().Be(0);
        Play(session, TimeSpan.FromSeconds(11)).Select(effect => effect.Effect).OfType<BombExplodedEffect>().Should().BeEmpty("nothing is left to explode");
        ArcadeEvents.ForConsumable(used).Should().Equal(new ArcadeCounterEvent(ArcadeEvents.BombsDefused, CounterKind.Total, 2));
        refused.Status.Should().Be(ConsumableUseStatus.NothingToClear);
        refused.IsUsed.Should().BeFalse();
    }

    [Fact]
    public void ARunsNinthExplosion_CountsForNineLives_Once()
    {
        ArcadeEvents.ForExplosions(8).Should().BeEmpty();
        ArcadeEvents.ForExplosions(9).Should().Equal(new ArcadeCounterEvent(ArcadeEvents.NineExplosionRuns, CounterKind.Total, 1));
        ArcadeEvents.ForExplosions(10).Should().BeEmpty("the run counted once");
    }

    internal static List<AppliedModifierEffect> Play(ArcadeSession session, TimeSpan time)
    {
        var effects = new List<AppliedModifierEffect>();
        for (TimeSpan played = TimeSpan.Zero; played < time; played += _tick)
        {
            effects.AddRange(session.Advance(_tick).Effects);
        }

        return effects;
    }

    // An Endless run with one bomb on T; from wave 2 (at 4 s) up to three, so a word on P S W at 4.05 s drops two more bombs
    // onto the top row beside it. T's fuse runs out at 10 s, between waves (they start at 8 and 12 s).
    private static ArcadeSession ChainOfThree()
    {
        var dictionary = new TrieDictionaryProvider();
        dictionary.LoadWords(["PSW"]);
        var rules = new ArcadeSessionRules
        {
            Mode = ArcadeMode.Endless,
            Board = GameMode.Standard,
            StartTime = TimeSpan.FromSeconds(60),
            WaveLength = TimeSpan.FromSeconds(4),
            Spawns = [new(BombModifier.ModifierId, 1.0, 1)],
            WaveSpawns = [new EndlessWave(2, [new(BombModifier.ModifierId, 1.0, 3)])],
        };
        var session = new ArcadeSession(rules, new BoardSeed(42), dictionary, new BoardSolver(dictionary, NullLogger<BoardSolver>.Instance));
        Play(session, TimeSpan.FromSeconds(4.05));
        session.Submit(ArcadeSessionTests.Path((0, 1), (0, 2), (0, 3))).Status.Should().Be(ArcadeWordStatus.Valid);
        session.Board.Tiles.Take(3).Should().AllSatisfy(tile => tile.Has(BombModifier.ModifierId).Should().BeTrue());
        return session;
    }

    private static (ArcadeSession Session, TrieDictionaryProvider Dictionary) Session(int bombs, params string[] words)
    {
        var dictionary = new TrieDictionaryProvider();
        dictionary.LoadWords(words);
        ArcadeSessionRules rules = ArcadeSessionTests.Level(timer: 60, spawns: bombs == 0 ? [] : [new(BombModifier.ModifierId, 1.0, bombs)]);
        return (new ArcadeSession(rules, new BoardSeed(42), dictionary, new BoardSolver(dictionary, NullLogger<BoardSolver>.Instance)), dictionary);
    }
}
