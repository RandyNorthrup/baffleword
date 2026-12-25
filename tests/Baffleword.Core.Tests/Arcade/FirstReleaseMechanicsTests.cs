// <copyright file="FirstReleaseMechanicsTests.cs" company="Randy Northrup">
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

public sealed class FirstReleaseMechanicsTests
{
    [Fact]
    public void EchoReusesOnlyItsOwnTileAndTheCascadeBurstsItOnce()
    {
        ArcadeSession session = Stage();
        TilePosition p = new(3, 0);
        TilePosition o = new(3, 1);
        Face(session, p, "P", "echo");
        Face(session, o, "O");
        var solver = new BoardSolver(Words(), NullLogger<BoardSolver>.Instance);
        solver.Solve(session.Board.ToGameBoard(), 3).Should().Contain("POP");
        WordPathFinder.TryFind(session.Board.ToGameBoard(), "POP", out _).Should().BeTrue();
        session.Submit([p, o, p]).IsValid.Should().BeTrue();
        session.Words.Should().ContainSingle(word => word.Word == "POP");
    }

    [Fact]
    public void LiveTvDoublesAScoringWordHoldsItsChannelAndPowersOffOnTheNextTrace()
    {
        ArcadeSession session = Stage();
        TilePosition c = new(3, 0);
        TilePosition a = new(3, 1);
        TilePosition t = new(3, 2);
        Face(session, c, "C", "retro-tv");
        Face(session, a, "A");
        Face(session, t, "T");
        ConsumableDefinition remote = ArcadeCatalog.Default.Economy.Consumables.Single(item => item.Kind == ConsumableKind.Remote);
        ConsumableEffects.Apply(session, remote).Status.Should().Be(ConsumableUseStatus.Used);
        session.Advance(TimeSpan.FromSeconds(4));
        ArcadeWordResult result = session.Submit([c, a, t]);
        result.IsValid.Should().BeTrue();
        result.Score!.TileMultiplier.Should().Be(2);
        result.Effects.Should().Contain(effect => effect.Effect is AdventureActionEffect && ((AdventureActionEffect)effect.Effect).Id == "crt-off");

        Face(session, c, "C", "retro-tv");
        Face(session, a, "A");
        Face(session, t, "P");
        session.Submit([c, a, t]).IsValid.Should().BeTrue();
        session.Board.TileAt(c).ModifierState.ChannelHold.Should().Be(TimeSpan.FromSeconds(10));
        string tuned = session.Board.TileAt(c).Face;
        session.Advance(TimeSpan.FromSeconds(6));
        session.Board.TileAt(c).Face.Should().Be(tuned);
    }

    [Fact]
    public void OverlappingStormElectrifiesFloodedSpacesAndRainbowPaysExactlyOneWord()
    {
        ArcadeSession flooded = Stage([new(WeatherKind.Flood, TimeSpan.FromSeconds(3)), new(WeatherKind.Thunderstorm, TimeSpan.FromSeconds(18))]);
        flooded.Advance(TimeSpan.FromSeconds(17));
        flooded.Board.WaterRows.Should().BeGreaterThan(0);
        flooded.Advance(TimeSpan.FromSeconds(1));
        flooded.Board.WaterRows.Should().Be(0);
        flooded.Board.Count("gold").Should().BeGreaterThanOrEqualTo(flooded.Board.Columns);

        ArcadeSession rainbow = Stage([new(WeatherKind.Rainbow, TimeSpan.FromSeconds(4))]);
        rainbow.Advance(TimeSpan.FromSeconds(5));
        TilePosition[] row = [new(3, 0), new(3, 1), new(3, 2)];
        Face(rainbow, row[0], "C");
        Face(rainbow, row[1], "A");
        Face(rainbow, row[2], "T");
        rainbow.Submit(row).Score!.EventMultiplier.Should().Be(3);
        Face(rainbow, row[0], "C");
        Face(rainbow, row[1], "A");
        Face(rainbow, row[2], "P");
        rainbow.Submit(row).Score!.EventMultiplier.Should().Be(1);
    }

    [Fact]
    public void RegionalEndlessCourseRepeatsAndEveryExtraTileCanBeEncountered()
    {
        ArcadeSessionRules rules = ArcadeSessionRules.ForEndless(ArcadeCatalog.Default.Endless);
        rules.SpawnsFor(20).Should().Equal(rules.SpawnsFor(12));
        rules.WeatherFor(21).Should().Equal(rules.WeatherFor(13));
        IEnumerable<string> all = Enumerable.Range(12, 8).SelectMany(w => rules.SpawnsFor(w)).Select(spawn => spawn.ModifierId);
        all.Should().Contain(AdventureTile.All.Where(tile => tile.Id != "blossom").Select(tile => tile.Id), "seeds grow blossoms");
    }

    [Fact]
    public void ThreeStarsAwardOneConstellationAndMeteorCratersBlockSelection()
    {
        ArcadeSession session = Stage([new(WeatherKind.MeteorShower, TimeSpan.FromSeconds(4))]);
        TilePosition[] path = [new(3, 0), new(3, 1), new(3, 2)];
        for (int i = 0; i < path.Length; i++)
        {
            Face(session, path[i], "CAT"[i].ToString(), "star");
        }

        ArcadeWordResult word = session.Submit(path);
        word.PointsAwarded.Should().BeGreaterThan(975);
        word.Effects.Should().ContainSingle(e => e.Effect is AdventureActionEffect && ((AdventureActionEffect)e.Effect).Id == "constellation");
        session.Advance(TimeSpan.FromSeconds(6));
        session.Board.Positions.Where(p => session.Board.TileAt(p).Has("stone")).Should().NotBeEmpty().And.OnlyContain(p => !session.Board.CanTrace(p));
    }

    [Fact]
    public void AWordBesideAGlitchTileDebugsItAndCountsForTheDebugger()
    {
        ArcadeSession session = Stage();
        TilePosition[] path = Cat(session);
        TilePosition glitch = new(2, 1);
        Face(session, glitch, "X", "glitch");
        session.Board.CanTrace(glitch).Should().BeFalse();
        ArcadeWordResult word = session.Submit(path);
        ArcadeEvents.ForWord(word).Should().ContainSingle(e => e.CounterId == "glitch.tiles-debugged").Which.Value.Should().Be(1);
    }

    [Fact]
    public void ShearsCutBothKindsOfVine()
    {
        ArcadeSession session = Stage();
        Face(session, new(0, 0), "A", "thorn-vine");
        Face(session, new(0, 3), "B", "vine");
        ConsumableDefinition shears = ArcadeCatalog.Default.Economy.Consumables.Single(item => item.Kind == ConsumableKind.CutVines);
        ConsumableUse use = ConsumableEffects.Apply(session, shears);
        use.Status.Should().Be(ConsumableUseStatus.Used);
        use.Cleared!.Squares.Should().HaveCount(2);
        session.Board.Tiles.Should().NotContain(tile => tile.Has("vine") || tile.Has("thorn-vine"));
    }

    [Theory]
    [InlineData(1000)]
    [InlineData(50)]
    public void AnIcicleHangsForNineSecondsHoweverOftenTheClockTicks(int tickMs)
    {
        ArcadeSession session = Stage();
        Face(session, new(1, 1), "I", "icicle");
        var tick = TimeSpan.FromMilliseconds(tickMs);
        for (TimeSpan time = tick; time < TimeSpan.FromSeconds(9); time += tick)
        {
            session.Advance(tick).Effects.Should().BeEmpty();
        }

        session.Board.TileAt(new(1, 1)).Has("icicle").Should().BeTrue();
        session.Advance(tick).Effects.Should().Contain(effect => effect.Effect is ClearModifierEffect);
        session.Board.TileAt(new(1, 1)).Modifier.Should().BeNull();
    }

    [Theory]
    [InlineData("alien-ufo", BossAttackKind.Beam)]
    [InlineData("steampunk-robot", BossAttackKind.GearTurn)]
    public void ABossMovesTilesAsManyTimesAsItsPhaseSays(string id, BossAttackKind kind)
    {
        BossDefinition boss = ArcadeCatalog.Default.Worlds.SelectMany(world => world.Levels).Select(level => level.Boss).First(found => found?.Id == id)!;
        foreach (BossPhaseDefinition phase in boss.Phases)
        {
            BossAttack attack = phase.Attacks.Single(found => found.Kind == kind);
            BossArena arena = BossArena.Start(boss with { Phases = [phase with { Attacks = [attack] }, phase with { Attacks = [attack] }] });
            ArcadeTick tick = arena.Session.Advance(phase.Countdown + boss.Telegraph);
            tick.Effects.Count(effect => effect.Effect is CycleTilesEffect).Should().Be(attack.Count * phase.AttacksPerCountdown);
        }
    }

    [Fact]
    public void TheSphinxCastsMiragesAndTheWizardNamesTheWordHeSteals()
    {
        static BossDefinition Boss(string id) => ArcadeCatalog.Default.Worlds.SelectMany(world => world.Levels).Select(level => level.Boss).First(found => found?.Id == id)!;
        BossDefinition sphinx = Boss("sphinx");
        ArcadeMechanics.OfBoss(sphinx).Should().Contain("mirage");
        BossAttack cast = sphinx.Phases[0].Attacks.Single(attack => attack.Kind == BossAttackKind.Mirage);
        BossArena sands = BossArena.Start(sphinx with { Phases = [.. sphinx.Phases.Select(phase => phase with { Attacks = [cast] })] });
        sands.Session.Advance(sphinx.Phases[0].Countdown + sphinx.Telegraph);
        sands.Session.Board.Count("mirage").Should().Be(cast.Count);

        BossDefinition wizard = Boss("wizard");
        BossArena library = BossArena.Start(wizard);
        string longest = library.SubmitAWord(5).Word;
        library.SubmitAWord(3);
        int before = library.Session.Score;
        ArcadeTick theft = library.Session.Advance(wizard.Phases[0].Countdown + wizard.Telegraph);
        ArcadeWord stolen = theft.Boss.Should().ContainSingle(notice => notice.Stolen != null).Which.Stolen!;
        stolen.Word.Should().Be(longest);
        library.Session.Score.Should().Be(before - stolen.Points);
        library.Session.Words.Should().NotContain(stolen);
    }

    private static TilePosition[] Cat(ArcadeSession session)
    {
        TilePosition[] path = [new(3, 0), new(3, 1), new(3, 2)];
        for (int i = 0; i < path.Length; i++)
        {
            Face(session, path[i], "CAT"[i].ToString());
        }

        return path;
    }

    private static TrieDictionaryProvider Words()
    {
        var words = new TrieDictionaryProvider();
        words.LoadWords(["CAT", "CAP", "POP"]);
        return words;
    }

    private static ArcadeSession Stage(IReadOnlyList<WeatherSchedule>? weather = null)
    {
        TrieDictionaryProvider words = Words();
        var rules = new ArcadeSessionRules { Mode = ArcadeMode.LevelRun, Board = GameMode.Standard, StartTime = TimeSpan.FromMinutes(2), Weather = weather ?? [] };
        return new ArcadeSession(rules, new BoardSeed(7), words, new BoardSolver(words, NullLogger<BoardSolver>.Instance));
    }

    private static void Face(ArcadeSession session, TilePosition position, string face, string? kind = null)
    {
        TileModifier? modifier = kind is null ? null : ModifierCatalog.Default.Get(kind);
        session.Board.Replace(position, session.Board.TileAt(position) with { Face = face, Modifier = modifier, ModifierState = modifier?.InitialState ?? default });
    }
}
