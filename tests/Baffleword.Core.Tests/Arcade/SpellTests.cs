// <copyright file="SpellTests.cs" company="Randy Northrup">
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
/// The spell words: each one traced on a board does what its element says to the tiles around it, the weather or the
/// clock, and nothing else; an ordinary word casts nothing. Words are traced along the board's top row and back through
/// the second, so the squares below them are their neighbors. Any word beside ice melts one layer of it, so the ice here
/// is three layers thick.
/// </summary>
public sealed class SpellTests
{
    private static readonly TilePosition _beside = new(1, 0);
    private static readonly TilePosition _far = new(3, 0);

    [Theory]
    [InlineData("FIRE", "Fire", "frozen")]
    [InlineData("BURN", "Fire", "frozen")]
    [InlineData("HEAT", "Fire", "frozen")]
    [InlineData("WATER", "Water", "burning")]
    [InlineData("DOUSE", "Water", "bomb")]
    [InlineData("RAIN", "Water", "flaming")]
    [InlineData("PRUNE", "Nature", "thorn-vine")]
    [InlineData("CHOP", "Nature", "thorn-vine")]
    [InlineData("SHEAR", "Nature", "thorn-vine")]
    public void AnElementsWord_ClearsWhatItCounters_BesideItOnly(string word, string element, string modifier)
    {
        ArcadeSession session = Stage(word);
        Put(session, _beside, modifier);
        Put(session, _far, modifier);

        ArcadeWordResult result = Trace(session, word);

        result.Spell.Should().Be(new SpellCast(word, element, element, FirstOnBoard: true, Countered: false));
        Cleared(result).Should().Equal(_beside);
        session.SpellCount.Should().Be(1);
    }

    [Fact]
    public void Blaze_MeltsTheWholeBoard()
    {
        ArcadeSession session = Stage("BLAZE");
        Put(session, _beside, "frozen");
        Put(session, _far, "frozen");

        Cleared(Trace(session, "BLAZE")).Should().BeEquivalentTo([_beside, _far]);
    }

    [Theory]
    [InlineData("BOOM")]
    [InlineData("BLAST")]
    public void ABlast_DefusesTheNearestBomb_ForABonus(string word)
    {
        ArcadeSession session = Stage(word);
        Put(session, new(2, 0), "bomb");
        Put(session, _far, "bomb");

        ArcadeWordResult result = Trace(session, word);

        Cleared(result).Should().Equal([new TilePosition(2, 0)], "the other bomb is further away");
        result.Effects.Should().ContainSingle(effect => effect.Trigger == ModifierTrigger.Spell && effect.Effect is ScoreBonusEffect).Which.Effect.Should().Be(new ScoreBonusEffect(150));
    }

    [Fact]
    public void ABlast_WithoutABomb_IsStillCast_AndPaysNothing()
    {
        ArcadeWordResult result = Trace(Stage("BLAST"), "BLAST");

        result.Spell!.Element.Should().Be("Blast");
        result.Effects.Should().NotContain(effect => effect.Trigger == ModifierTrigger.Spell);
    }

    [Fact]
    public void Dry_LowersTheFloodByARow_AndDoesNothingOnDryLand()
    {
        ArcadeSession flooded = Stage("DRY");
        flooded.Board.SetWater(2);
        Trace(flooded, "DRY");
        flooded.Board.WaterRows.Should().Be(1);

        ArcadeWordResult dry = Trace(Stage("DRY"), "DRY");
        dry.Spell!.Element.Should().Be("Drain");
        dry.Effects.Should().NotContain(effect => effect.Trigger == ModifierTrigger.Spell);
    }

    [Theory]
    [InlineData("COOL", WeatherKind.Heatwave)]
    [InlineData("LIGHT", WeatherKind.Eclipse)]
    [InlineData("POWER", WeatherKind.PowerSurge)]
    public void AWordAgainstRunningWeather_EndsIt_ButCantStopWhatHasNotStarted(string word, WeatherKind kind)
    {
        ArcadeSession running = Stage(word, new WeatherSchedule(kind, TimeSpan.FromSeconds(5)));
        running.Advance(TimeSpan.FromSeconds(6));
        ArcadeSession waiting = Stage(word, new WeatherSchedule(kind, TimeSpan.FromSeconds(5)));

        Trace(running, word).Spell!.Countered.Should().BeTrue();
        Trace(waiting, word).Spell!.Countered.Should().BeFalse("the weather isn't here yet");
    }

    [Theory]
    [InlineData("BRACE", WeatherKind.Earthquake)]
    [InlineData("CALM", WeatherKind.WindGust)]
    [InlineData("STILL", WeatherKind.Tornado)]
    public void AWordOfReadiness_CancelsTheNextOne_BeforeItArrives(string word, WeatherKind kind)
    {
        ArcadeSession session = Stage(word, new WeatherSchedule(kind, TimeSpan.FromSeconds(5)));

        SpellCast cast = Trace(session, word).Spell!;
        List<WeatherNotice> after = [];
        for (int second = 0; second < 15; second++)
        {
            after.AddRange(session.Advance(TimeSpan.FromSeconds(1)).Weather);
        }

        cast.Countered.Should().BeTrue();
        after.Should().NotContain(notice => notice.Kind == kind && notice.Phase == WeatherPhase.Started);
    }

    [Fact]
    public void Calm_SaysWhetherItStoppedAGust()
    {
        Trace(Stage("CALM", new WeatherSchedule(WeatherKind.WindGust, TimeSpan.FromSeconds(5))), "CALM").Spell!.Message.Should().Be("Gust canceled");
        Trace(Stage("CALM"), "CALM").Spell!.Message.Should().Be("Calm");
    }

    [Theory]
    [InlineData("curse")]
    [InlineData("ink")]
    [InlineData("canopy")]
    [InlineData("fog")]
    public void Light_LiftsWhatHidesLetters_AnywhereOnTheBoard(string modifier)
    {
        ArcadeSession session = Stage("GLOW");
        Put(session, _far, modifier);

        Cleared(Trace(session, "GLOW")).Should().Equal(_far);
    }

    [Fact]
    public void Frost_FreezesTheClock_OnceABoard()
    {
        ArcadeSession session = Stage(["FROST", "FREEZE"]);

        SpellCast first = Trace(session, "FROST").Spell!;
        session.Timer.IsFrozen.Should().BeTrue();
        session.Advance(TimeSpan.FromSeconds(4));
        SpellCast second = Trace(session, "FREEZE").Spell!;

        first.Message.Should().Be("Clock frozen");
        second.Message.Should().Be("Frost");
        session.Timer.IsFrozen.Should().BeFalse("the clock freezes for one spell a board");
    }

    [Fact]
    public void Gold_GildsOnePlainTileOffTheWord()
    {
        ArcadeSession session = Stage("GOLD");

        ArcadeWordResult result = Trace(session, "GOLD");

        PlaceModifierEffect placed = result.Effects.Where(effect => effect.Trigger == ModifierTrigger.Spell).Should().ContainSingle().Which.Effect.Should().BeOfType<PlaceModifierEffect>().Which;
        placed.ModifierId.Should().Be("gold");
        result.Path.Should().NotContain(placed.Position);
    }

    [Fact]
    public void AnOrdinaryWord_CastsNothing()
    {
        ArcadeSession session = Stage("PLAIN");
        Put(session, _beside, "lava");

        ArcadeWordResult result = Trace(session, "PLAIN");

        result.IsValid.Should().BeTrue();
        result.Spell.Should().BeNull();
        session.SpellCount.Should().Be(0);
    }

    private static List<TilePosition> Cleared(ArcadeWordResult result) =>
        [.. result.Effects.Where(effect => effect.Trigger == ModifierTrigger.Spell && effect.Applied).Select(effect => effect.Effect).OfType<ClearModifierEffect>().Select(effect => effect.Position)];

    private static ArcadeWordResult Trace(ArcadeSession session, string word)
    {
        int last = session.Board.Columns - 1;
        TilePosition[] path = [.. Enumerable.Range(0, word.Length).Select(i => i <= last ? new TilePosition(0, i) : new TilePosition(1, last - (i - last - 1)))];
        for (int i = 0; i < path.Length; i++)
        {
            session.Board.Replace(path[i], session.Board.TileAt(path[i]) with { Face = word[i].ToString(), Modifier = null, ModifierState = default });
        }

        ArcadeWordResult result = session.Submit(path);
        result.IsValid.Should().BeTrue($"{word} is traced on the board");
        return result;
    }

    private static void Put(ArcadeSession session, TilePosition position, string kind)
    {
        TileModifier modifier = ModifierCatalog.Default.Get(kind);
        ModifierState state = kind == FrozenModifier.ModifierId ? modifier.InitialState with { Charges = 3 } : modifier.InitialState;
        session.Board.Replace(position, session.Board.TileAt(position) with { Modifier = modifier, ModifierState = state });
    }

    private static ArcadeSession Stage(string word, params WeatherSchedule[] weather) => Stage([word], weather);

    private static ArcadeSession Stage(string[] spellbook, params WeatherSchedule[] weather)
    {
        var words = new TrieDictionaryProvider();
        words.LoadWords(spellbook);
        var rules = new ArcadeSessionRules { Mode = ArcadeMode.LevelRun, Board = GameMode.Standard, StartTime = TimeSpan.FromMinutes(2), Weather = weather };
        return new ArcadeSession(rules, new BoardSeed(7), words, new BoardSolver(words, NullLogger<BoardSolver>.Instance));
    }
}
