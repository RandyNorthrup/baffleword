// <copyright file="TargetedConsumableTests.cs" company="Randy Northrup">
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
/// In Core: Wild, Swap, Hammer and Lightning Rod each name the tiles they can take (a plain tile, any tile above
/// the water, an Ash or frozen tile, plain tiles); used with picks they make a wildcard, swap two tiles, smash a tile
/// out with the cascade, or send the next storm onto the tiles picked and only them. Without picks a consumable with
/// nothing to take is refused and kept, and otherwise asks for its picks; a pick the board no longer allows is refused
/// and kept. The board is seed 42's deal, T P S W / V A N E / I N N E / U P M D.
/// </summary>
public sealed class TargetedConsumableTests
{
    [Fact]
    public void TheCandidates_AreThePlainTiles_AnyTileAboveTheWater_OrTheAshAndIce()
    {
        ArcadeSession session = Session([new(FrozenModifier.ModifierId, 1.0, 1), new(AshModifier.ModifierId, 1.0, 1)]);
        int all = session.Board.Tiles.Count;

        ConsumableTarget.Candidates(session, ConsumableKind.Wild).Should().HaveCount(all - 2).And.NotContain([At(0, 0), At(0, 1)]);
        ConsumableTarget.Candidates(session, ConsumableKind.LightningRod).Should().HaveCount(all - 2);
        ConsumableTarget.Candidates(session, ConsumableKind.Swap).Should().HaveCount(all);
        ConsumableTarget.Candidates(session, ConsumableKind.Hammer).Should().Equal(At(0, 0), At(0, 1));
        ConsumableTarget.Candidates(session, ConsumableKind.Shake).Should().BeEmpty("Shake takes no tiles");
        ConsumableTarget.PicksOf(ConsumableKind.LightningRod).Should().Be((2, 4));
    }

    [Fact]
    public void Wild_MakesThePickedTileAWildcard_AndPutsTheHintOut()
    {
        ArcadeSession session = Session([], "TAV");
        session.LightHint().Should().NotBeNull();

        ConsumableUse used = ConsumableEffects.Apply(session, Consumable(ConsumableKind.Wild), [At(2, 2)]);

        used.Status.Should().Be(ConsumableUseStatus.Used);
        used.Picked.Should().Equal(At(2, 2));
        session.Board.TileAt(At(2, 2)).IsWildcard.Should().BeTrue();
        session.LitHint.Should().BeNull();
    }

    [Fact]
    public void Swap_SwapsTheTwoPickedTiles_EachWithItsModifier()
    {
        ArcadeSession session = Session([new(BombModifier.ModifierId, 1.0, 1)]);
        ArcadeTile bomb = session.Board.TileAt(At(0, 0));
        ArcadeTile other = session.Board.TileAt(At(3, 3));

        ConsumableUse used = ConsumableEffects.Apply(session, Consumable(ConsumableKind.Swap), [At(0, 0), At(3, 3)]);

        used.Moves.Should().Equal(new TileMove(bomb.Id, At(0, 0), At(3, 3)), new TileMove(other.Id, At(3, 3), At(0, 0)));
        session.Board.TileAt(At(3, 3)).Should().Be(bomb);
        session.Board.TileAt(At(0, 0)).Should().Be(other);
    }

    [Fact]
    public void Hammer_SmashesThePickedAshOrIce_WhichLeavesWithTheCascade()
    {
        ArcadeSession session = Session([new(FrozenModifier.ModifierId, 1.0, 1, Charges: 3)]);
        int ice = session.Board.TileAt(At(0, 0)).Id;

        ConsumableUse wrong = ConsumableEffects.Apply(session, Consumable(ConsumableKind.Hammer), [At(1, 1)]);
        ConsumableUse used = ConsumableEffects.Apply(session, Consumable(ConsumableKind.Hammer), [At(0, 0)]);

        wrong.Status.Should().Be(ConsumableUseStatus.TargetGone, "a plain tile isn't the Hammer's");
        used.Status.Should().Be(ConsumableUseStatus.Used);
        used.Cascade!.Burst.Should().ContainSingle().Which.TileId.Should().Be(ice, "all three layers go at once");
        session.Board.Tiles.Should().NotContain(tile => tile.Id == ice);
    }

    [Fact]
    public void ALightningRod_SendsTheNextStormOntoTheTilesPicked_AndOnlyThem()
    {
        ArcadeSession session = Session([], weather: [new(WeatherKind.Thunderstorm, TimeSpan.FromSeconds(5))]);
        TilePosition[] picks = [At(3, 0), At(1, 2), At(2, 3)];
        int[] ids = [.. picks.Select(square => session.Board.TileAt(square).Id)];

        ConsumableUse used = ConsumableEffects.Apply(session, Consumable(ConsumableKind.LightningRod), picks);
        IReadOnlyList<int>? waiting = session.LightningRod;
        ConsumableUse another = ConsumableEffects.Apply(session, Consumable(ConsumableKind.LightningRod), [At(0, 0), At(0, 1)]);
        List<AppliedModifierEffect> storm = BombTileTests.Play(session, TimeSpan.FromSeconds(12));

        used.Status.Should().Be(ConsumableUseStatus.Used);
        waiting.Should().Equal(ids);
        another.Status.Should().Be(ConsumableUseStatus.AlreadyRunning, "one rod waits for its storm");
        storm.Where(effect => effect.Trigger == ModifierTrigger.Weather && effect.Effect is PlaceModifierEffect)
            .Select(effect => session.Board.TileAt(((PlaceModifierEffect)effect.Effect).Position).Id)
            .Should().Equal(ids, "the storm struck each tile picked, in order, and nothing else");
        session.LightningRod.Should().BeNull("the storm took the rod");
    }

    [Fact]
    public void WithoutPicks_OneWithNothingToTakeIsRefused_AndOneWithSomethingAsksForItsPicks()
    {
        ArcadeSession session = Session([]);

        ConsumableUse hammer = ConsumableEffects.Apply(session, Consumable(ConsumableKind.Hammer));
        ConsumableUse wild = ConsumableEffects.Apply(session, Consumable(ConsumableKind.Wild));
        ConsumableUse oneForASwap = ConsumableEffects.Apply(session, Consumable(ConsumableKind.Swap), [At(0, 0)]);
        ConsumableUse twice = ConsumableEffects.Apply(session, Consumable(ConsumableKind.Swap), [At(0, 0), At(0, 0)]);

        hammer.Status.Should().Be(ConsumableUseStatus.NothingToPick, "no Ash or ice to smash");
        wild.Status.Should().Be(ConsumableUseStatus.NeedsTargets);
        (hammer.IsUsed, wild.IsUsed).Should().Be((false, false));
        oneForASwap.Status.Should().Be(ConsumableUseStatus.TargetGone, "a swap takes two tiles");
        twice.Status.Should().Be(ConsumableUseStatus.TargetGone, "and two different ones");
    }

    private static TilePosition At(int row, int column) => new(row, column);

    private static ConsumableDefinition Consumable(ConsumableKind kind) => ArcadeCatalog.Default.Economy.Consumables.Single(item => item.Kind == kind);

    private static ArcadeSession Session(IReadOnlyList<ModifierSpawn> spawns, string? word = null, IReadOnlyList<WeatherSchedule>? weather = null)
    {
        var dictionary = new TrieDictionaryProvider();
        dictionary.LoadWords(word is null ? [] : [word]);
        ArcadeSessionRules rules = ArcadeSessionTests.Level(timer: 90, spawns: spawns) with { Weather = weather ?? [] };
        return new ArcadeSession(rules, new BoardSeed(42), dictionary, new BoardSolver(dictionary, NullLogger<BoardSolver>.Instance));
    }
}
