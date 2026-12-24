// <copyright file="LightningTileTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Achievements;
using Baffleword.Core.Arcade;
using Baffleword.Core.Dictionary;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// A lightning tile stays charged for 10 s; used in a valid word, it chains to every other tile with its
/// letter, which burst with the word for 50 points each; left unused, it discharges and its plain neighbors can't be
/// traced for 3 s. The board is seed 42's deal, T P S W / V A N E / I N N E / U P M D; six Fire Opals fill the first
/// squares, so the lightning falls on the N at row 2, column 3, and the other N tiles are at row 3, columns 2 and 3.
/// </summary>
public sealed class LightningTileTests
{
    [Fact]
    public void UsedWhileCharged_ItChainsToEveryOtherTileWithItsLetter_EachBurstingFor50Points()
    {
        (ArcadeSession session, _) = Session("ANE");

        ArcadeWordResult result = session.Submit(ArcadeSessionTests.Path((1, 1), (1, 2), (1, 3)));

        result.Effects.Select(effect => effect.Effect).Should().Equal(
            new LightningChainEffect(new TilePosition(1, 2), 3),
            new BurstEffect(new TilePosition(2, 1)),
            new ScoreBonusEffect(50),
            new BurstEffect(new TilePosition(2, 2)),
            new ScoreBonusEffect(50));
        result.Cascade.Burst.Select(burst => burst.Position).Should().Contain([new TilePosition(2, 1), new TilePosition(2, 2)]);
        ArcadeEvents.ForEffects(result.Effects).Should().Contain(new ArcadeCounterEvent(ArcadeEvents.LightningChains, CounterKind.Total, 1));
    }

    [Fact]
    public void LeftUnused_ItDischarges_AndStunsItsPlainNeighboursFor3s()
    {
        (ArcadeSession session, _) = Session();

        List<AppliedModifierEffect> charged = BombTileTests.Play(session, TimeSpan.FromSeconds(9.9));
        List<AppliedModifierEffect> discharge = BombTileTests.Play(session, TimeSpan.FromSeconds(0.2));
        TilePosition[] stunned = [.. session.Board.Positions.Where(square => session.Board.TileAt(square).Has(StunnedModifier.ModifierId))];
        bool tracedWhileStunned = stunned.Any(session.Board.CanTrace);
        BombTileTests.Play(session, TimeSpan.FromSeconds(3.05));

        charged.Select(effect => effect.Effect).OfType<LightningDischargedEffect>().Should().BeEmpty("it stays charged for 10 s");
        discharge.Select(effect => effect.Effect).Should().Contain(new LightningDischargedEffect(new TilePosition(1, 2)));
        session.Board.TileAt(new TilePosition(1, 2)).Modifier.Should().BeNull("the discharged tile is plain");
        stunned.Should().BeEquivalentTo(ArcadeSessionTests.Path((1, 3), (2, 1), (2, 2), (2, 3)), "its plain neighbors, not the Fire Opals");
        tracedWhileStunned.Should().BeFalse("a stunned tile can't be traced");
        stunned.Should().AllSatisfy(square => session.Board.CanTrace(square).Should().BeTrue("3 s later the stun is over"));
    }

    [Fact]
    public void ALightningTileUsedAfterItsCharge_ChainsNothing()
    {
        (ArcadeSession session, _) = Session("ANE");
        session.Advance(TimeSpan.FromSeconds(10));

        ArcadeWordResult result = session.Submit(ArcadeSessionTests.Path((1, 1), (1, 2), (1, 3)));

        result.Effects.Select(effect => effect.Effect).OfType<LightningChainEffect>().Should().BeEmpty();
    }

    private static (ArcadeSession Session, TrieDictionaryProvider Dictionary) Session(params string[] words)
    {
        var dictionary = new TrieDictionaryProvider();
        dictionary.LoadWords(words);
        ArcadeSessionRules rules = ArcadeSessionTests.Level(timer: 60, spawns: [new(FireOpalModifier.ModifierId, 1.0, 6), new(LightningModifier.ModifierId, 1.0, 1)]);
        return (new ArcadeSession(rules, new BoardSeed(42), dictionary, new BoardSolver(dictionary, NullLogger<BoardSolver>.Instance)), dictionary);
    }
}
