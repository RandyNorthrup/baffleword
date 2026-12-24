// <copyright file="StageToolTests.cs" company="Randy Northrup">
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
/// The tools that work on the whole stage: the vacuum, the shield, the lantern, the remote, the brace and the pump. Each
/// does its job once, and is refused, and so kept, when the stage has nothing for it to do.
/// </summary>
public sealed class StageToolTests
{
    [Fact]
    public void WithNothingToDo_EveryStageToolIsRefused_AndKept()
    {
        ArcadeSession session = Stage();

        foreach (ConsumableKind kind in new[] { ConsumableKind.Vacuum, ConsumableKind.Shield, ConsumableKind.Remote, ConsumableKind.Brace, ConsumableKind.DrainWater, ConsumableKind.MeltIce, ConsumableKind.CutVines, ConsumableKind.DefuseBombs })
        {
            ConsumableUse use = Use(session, kind);
            use.Status.Should().Be(ConsumableUseStatus.NothingToClear, $"{kind} has nothing to work on");
            use.IsUsed.Should().BeFalse();
        }

        ConsumableDefinition life = ArcadeCatalog.Default.Economy.Consumables[0] with { Kind = ConsumableKind.ExtraLife };
        ConsumableEffects.Apply(session, life).Status.Should().Be(ConsumableUseStatus.NotInPlay, "a life is for a lost level");
    }

    [Theory]
    [InlineData("buried-sand")]
    [InlineData("quicksand")]
    [InlineData("fog")]
    public void TheVacuum_TakesSandAndFog_AndLeavesTheRest(string modifier)
    {
        ArcadeSession session = Stage();
        Put(session, new(0, 0), modifier);
        Put(session, new(2, 2), modifier);
        Put(session, new(3, 3), "gold");

        Use(session, ConsumableKind.Vacuum).IsUsed.Should().BeTrue();

        session.Board.Tiles.Should().NotContain(tile => tile.Has(modifier));
        session.Board.TileAt(new(3, 3)).Has("gold").Should().BeTrue();
    }

    [Fact]
    public void TheVacuum_EndsARunningSandstorm()
    {
        ArcadeSession session = Stage(new WeatherSchedule(WeatherKind.Sandstorm, TimeSpan.FromSeconds(5)));
        session.Advance(TimeSpan.FromSeconds(6));

        Use(session, ConsumableKind.Vacuum).IsUsed.Should().BeTrue();

        session.Advance(TimeSpan.FromSeconds(1)).Weather.Should().Contain(notice => notice.Kind == WeatherKind.Sandstorm && notice.Phase == WeatherPhase.Ended);
    }

    [Fact]
    public void AShield_IsRaisedAgainstMeteors_Once_AndTakesTheShower()
    {
        ArcadeSession session = Stage(new WeatherSchedule(WeatherKind.MeteorShower, TimeSpan.FromSeconds(5)));

        Use(session, ConsumableKind.Shield).IsUsed.Should().BeTrue();
        session.ShieldReady.Should().BeTrue();
        Use(session, ConsumableKind.Shield).Status.Should().Be(ConsumableUseStatus.AlreadyRunning);
        for (int second = 0; second < 20; second++)
        {
            session.Advance(TimeSpan.FromSeconds(1));
        }

        session.ShieldReady.Should().BeFalse("the shower spent it");
        session.Board.Tiles.Should().NotContain(tile => tile.Has("stone"), "no meteor landed");
    }

    [Theory]
    [InlineData("fire-dragon")]
    [InlineData("ice-dragon")]
    public void AShield_StopsADragonsNextBreath_AndOnlyThat(string id)
    {
        BossDefinition dragon = ArcadeCatalog.Default.Worlds.SelectMany(world => world.Levels).Select(level => level.Boss).First(boss => boss?.Id == id)!;
        TimeSpan attack = dragon.Phases[0].Countdown + dragon.Telegraph;
        ArcadeSession session = BossArena.Start(dragon).Session;

        Use(session, ConsumableKind.Shield).IsUsed.Should().BeTrue();
        ArcadeTick guarded = session.Advance(attack);
        ArcadeTick open = session.Advance(attack);

        guarded.Boss.Should().Contain(notice => notice.Kind == BossNoticeKind.Attack);
        guarded.Effects.Where(effect => effect.Trigger == ModifierTrigger.Boss).Should().NotBeEmpty().And.OnlyContain(effect => !effect.Applied);
        session.ShieldReady.Should().BeFalse("one breath spends it");
        open.Effects.Should().Contain(effect => effect.Trigger == ModifierTrigger.Boss && effect.Applied, "the next breath lands");
    }

    [Fact]
    public void ALantern_LightsTheStage_Once()
    {
        ArcadeSession session = Stage();

        Use(session, ConsumableKind.Lantern).IsUsed.Should().BeTrue();

        session.LanternLit.Should().BeTrue();
        Use(session, ConsumableKind.Lantern).Status.Should().Be(ConsumableUseStatus.AlreadyRunning);
    }

    [Fact]
    public void TheBrace_CancelsTheNextEarthquake()
    {
        ArcadeSession session = Stage(new WeatherSchedule(WeatherKind.Earthquake, TimeSpan.FromSeconds(5)));

        Use(session, ConsumableKind.Brace).IsUsed.Should().BeTrue();

        for (int second = 0; second < 15; second++)
        {
            session.Advance(TimeSpan.FromSeconds(1)).Weather.Should().NotContain(notice => notice.Kind == WeatherKind.Earthquake && notice.Phase == WeatherPhase.Started);
        }
    }

    [Fact]
    public void AfterTheRound_NothingApplies()
    {
        ArcadeSession session = Stage();
        session.Advance(TimeSpan.FromMinutes(3));

        Use(session, ConsumableKind.SlowMo).Status.Should().Be(ConsumableUseStatus.SessionOver);
    }

    private static ConsumableUse Use(ArcadeSession session, ConsumableKind kind) =>
        ConsumableEffects.Apply(session, ArcadeCatalog.Default.Economy.Consumables.Single(item => item.Kind == kind));

    private static void Put(ArcadeSession session, TilePosition position, string kind)
    {
        TileModifier modifier = ModifierCatalog.Default.Get(kind);
        session.Board.Replace(position, session.Board.TileAt(position) with { Modifier = modifier, ModifierState = modifier.InitialState });
    }

    private static ArcadeSession Stage(params WeatherSchedule[] weather)
    {
        var words = new TrieDictionaryProvider();
        words.LoadWords(["CAT"]);
        var rules = new ArcadeSessionRules { Mode = ArcadeMode.LevelRun, Board = GameMode.Standard, StartTime = TimeSpan.FromMinutes(2), Weather = weather };
        return new ArcadeSession(rules, new BoardSeed(7), words, new BoardSolver(words, NullLogger<BoardSolver>.Instance));
    }
}
