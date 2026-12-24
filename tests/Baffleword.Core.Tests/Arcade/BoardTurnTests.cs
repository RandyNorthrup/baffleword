// <copyright file="BoardTurnTests.cs" company="Randy Northrup">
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
/// A board turn is announced for 3 s, then the board turns a quarter turn clockwise, every tile with its
/// modifier and its letter; Anchor keeps turns and wind gusts off the board for 20 s, and is refused and kept while
/// anchored. The board is seed 42's deal; a spawn chance of 1 puts a bomb on T.
/// </summary>
public sealed class BoardTurnTests
{
    private static readonly ConsumableDefinition _anchor = ArcadeCatalog.Default.Economy.Consumables.Single(item => item.Kind == ConsumableKind.Anchor);

    [Fact]
    public void ABoardTurn_IsAnnounced3sAhead_ThenTurnsTheBoardAQuarterTurnClockwise_WithItsTilesAndModifiers()
    {
        ArcadeSession session = Session(bomb: true, new WeatherSchedule(WeatherKind.BoardTurn, TimeSpan.FromSeconds(5)));
        ArcadeTile[] before = [.. session.Board.Tiles];
        int size = session.Board.Rows;

        ArcadeTick early = session.Advance(TimeSpan.FromSeconds(1.9));
        ArcadeTick announced = session.Advance(TimeSpan.FromSeconds(0.2));
        ArcadeTick unturned = session.Advance(TimeSpan.FromSeconds(2.8));
        ArcadeTile[] waiting = [.. session.Board.Tiles];
        ArcadeTick turned = session.Advance(TimeSpan.FromSeconds(0.2));

        early.Weather.Should().BeEmpty();
        announced.Weather.Should().ContainSingle().Which.Should().Be(new WeatherNotice(WeatherKind.BoardTurn, WeatherPhase.Announced, TimeSpan.FromSeconds(5), null));
        unturned.Weather.Should().BeEmpty();
        waiting.Select(Look).Should().Equal(before.Select(Look), "nothing turns while it is announced");
        turned.Effects.Should().ContainSingle(effect => effect.Effect is BoardTurnEffect).Which.Applied.Should().BeTrue();
        foreach (TilePosition from in before.Select((_, i) => new TilePosition(i / size, i % size)))
        {
            Look(session.Board.TileAt(new TilePosition(from.Column, size - 1 - from.Row))).Should().Be(Look(before[(from.Row * size) + from.Column]), $"the tile from {from} turned with its modifier and letter");
        }

        session.Board.TileAt(new TilePosition(0, size - 1)).Has(BombModifier.ModifierId).Should().BeTrue("T's bomb went with it to the top right");
    }

    [Fact]
    public void Anchor_KeepsTurnsAndGustsOffTheBoardFor20s_AndIsRefusedAndKeptWhileAnchored()
    {
        ArcadeSession session = Session(
            bomb: false,
            new WeatherSchedule(WeatherKind.BoardTurn, TimeSpan.FromSeconds(5)),
            new WeatherSchedule(WeatherKind.WindGust, TimeSpan.FromSeconds(12)),
            new WeatherSchedule(WeatherKind.BoardTurn, TimeSpan.FromSeconds(25)));
        session.Advance(TimeSpan.FromSeconds(1));
        ConsumableUse anchored = ConsumableEffects.Apply(session, _anchor);
        ArcadeTile[] before = [.. session.Board.Tiles];

        ConsumableUse again = ConsumableEffects.Apply(session, _anchor);
        List<AppliedModifierEffect> held = BombTileTests.Play(session, TimeSpan.FromSeconds(19));
        ArcadeTile[] heldBoard = [.. session.Board.Tiles];
        List<AppliedModifierEffect> free = BombTileTests.Play(session, TimeSpan.FromSeconds(6));

        anchored.Status.Should().Be(ConsumableUseStatus.Used);
        session.AnchoredUntil.Should().Be(TimeSpan.FromSeconds(21));
        again.Status.Should().Be(ConsumableUseStatus.AlreadyRunning, "the board is already anchored");
        again.IsUsed.Should().BeFalse();
        held.Where(effect => effect.Effect is BoardTurnEffect or ChangeFaceEffect && effect.Trigger == ModifierTrigger.Weather)
            .Should().NotBeEmpty().And.AllSatisfy(effect => effect.Applied.Should().BeFalse("Anchor holds the board"));
        heldBoard.Select(Look).Should().Equal(before.Select(Look), "nothing turned or changed face");
        session.IsAnchored.Should().BeFalse();
        free.Should().Contain(effect => effect.Effect is BoardTurnEffect && effect.Applied, "the anchor let go at 21 s, so the turn at 25 s turned the board");
    }

    // A tile as the board shows it: which tile, its letter and its modifier.
    private static (int Id, string Face, string? Modifier) Look(ArcadeTile tile) => (tile.Id, tile.Face, tile.Modifier?.Id);

    private static ArcadeSession Session(bool bomb, params WeatherSchedule[] weather)
    {
        var dictionary = new TrieDictionaryProvider();
        ArcadeSessionRules rules = ArcadeSessionTests.Level(timer: 90, spawns: bomb ? [new(BombModifier.ModifierId, 1.0, 1)] : []) with { Weather = weather };
        return new ArcadeSession(rules, new BoardSeed(42), dictionary, new BoardSolver(dictionary, NullLogger<BoardSolver>.Instance));
    }
}
