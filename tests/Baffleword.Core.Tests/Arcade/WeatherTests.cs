// <copyright file="WeatherTests.cs" company="Randy Northrup">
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
/// A level's weather starts on its schedule, announced 2 s ahead, plays as tabled (Golden Hour's
/// Coins on new tiles, a Blizzard's frost every 3 s, an Eruption's three lava bombs over 4 s, a Thunderstorm's 2 to 4
/// strikes) and ends, a long step landing its bombs where short ticks would; the same seed and moves give the same
/// weather; an event that
/// changes the board puts the lit hint out; and an Endless wave brings its weather from the wave's start. The board is
/// seed 42's deal.
/// </summary>
public sealed class WeatherTests
{
    [Theory]
    [InlineData(WeatherKind.GoldenHour, 10)]
    [InlineData(WeatherKind.Blizzard, 12)]
    [InlineData(WeatherKind.Eruption, 4)]
    [InlineData(WeatherKind.Thunderstorm, 6)]
    [InlineData(WeatherKind.Flood, 24)]
    public void AnEvent_IsAnnounced2sAhead_ThenStarts_AndEnds(WeatherKind kind, int seconds)
    {
        ArcadeSession session = Session(kind, at: 10);
        var notices = new List<(TimeSpan At, WeatherNotice Notice)>();

        for (int i = 0; i < 1200; i++)
        {
            ArcadeTick tick = session.Advance(TimeSpan.FromMilliseconds(50));
            notices.AddRange(tick.Weather.Select(notice => (session.Timer.Elapsed, notice)));
        }

        notices.Select(entry => entry.Notice.Phase).Should().Equal(WeatherPhase.Announced, WeatherPhase.Started, WeatherPhase.Ended);
        notices.Should().AllSatisfy(entry => entry.Notice.Kind.Should().Be(kind));
        notices[0].At.Should().BeCloseTo(TimeSpan.FromSeconds(8), TimeSpan.FromMilliseconds(50), "announced 2 s ahead");
        notices[1].At.Should().BeCloseTo(TimeSpan.FromSeconds(10), TimeSpan.FromMilliseconds(50));
        notices[2].At.Should().BeCloseTo(TimeSpan.FromSeconds(10 + seconds), TimeSpan.FromMilliseconds(50));
    }

    [Fact]
    public void GoldenHour_PutsCoinsOnNewTiles_OnlyWhileItLasts()
    {
        ArcadeTuning tuning = ArcadeTuning.Shipped with { Weather = ArcadeTuning.Shipped.Weather with { GoldenHourCoinChance = 1 } };
        var dictionary = new TrieDictionaryProvider();
        ArcadeSession session = Session(WeatherKind.GoldenHour, at: 2, tuning, dictionary);

        string?[] before = NewTiles(session, ArcadeSessionTests.SubmitFreshWord(session, dictionary));
        session.Advance(TimeSpan.FromSeconds(2));
        string?[] during = NewTiles(session, ArcadeSessionTests.SubmitFreshWord(session, dictionary));
        session.Advance(TimeSpan.FromSeconds(10));
        string?[] after = NewTiles(session, ArcadeSessionTests.SubmitFreshWord(session, dictionary));

        before.Should().HaveCount(3).And.AllSatisfy(modifier => modifier.Should().BeNull());
        during.Should().HaveCount(3).And.AllSatisfy(modifier => modifier.Should().Be(CoinModifier.ModifierId, "Golden Hour puts Coins on new tiles"));
        after.Should().HaveCount(3).And.AllSatisfy(modifier => modifier.Should().BeNull("Golden Hour is over"));
    }

    [Fact]
    public void ABlizzard_FreezesAPlainTileEvery3s()
    {
        ArcadeSession session = Session(WeatherKind.Blizzard, at: 2);

        List<AppliedModifierEffect> effects = BombTileTests.Play(session, TimeSpan.FromSeconds(15));

        effects.Where(effect => effect.Trigger == ModifierTrigger.Weather).Should().HaveCount(4, "frost at 3, 6, 9 and 12 s into the Blizzard")
            .And.AllSatisfy(effect => effect.Should().Match<AppliedModifierEffect>(placed => placed.Applied && placed.ModifierId == "weather:blizzard"
                && placed.Effect is PlaceModifierEffect && ((PlaceModifierEffect)placed.Effect).ModifierId == FrozenModifier.ModifierId));
        session.Board.Count(FrozenModifier.ModifierId).Should().Be(4);
    }

    [Fact]
    public void AnEruption_LandsThreeLavaBombsOver4s()
    {
        ArcadeSession session = Session(WeatherKind.Eruption, at: 2);

        List<AppliedModifierEffect> effects = BombTileTests.Play(session, TimeSpan.FromSeconds(6.1));

        effects.Where(effect => effect.Trigger == ModifierTrigger.Weather).Select(effect => ((PlaceModifierEffect)effect.Effect).ModifierId).Should().Equal("lava", "lava", "lava");
        session.Board.Count(LavaModifier.ModifierId).Should().Be(3);
    }

    [Fact]
    public void AStepSpanningSeveralLavaBombs_LandsThemWhereShortTicksWould_DroppingNone()
    {
        // A stalled frame plays all three of the Eruption's bombs in one step; each lands on a square no earlier one in the
        // step took, so they land where 50 ms ticks put them, and none is dropped on another's lava.
        ArcadeSession ticked = Session(WeatherKind.Eruption, at: 2);
        ArcadeSession stalled = Session(WeatherKind.Eruption, at: 2);

        List<AppliedModifierEffect> fine = BombTileTests.Play(ticked, TimeSpan.FromSeconds(6.1));
        stalled.Advance(TimeSpan.FromSeconds(1.9));
        IReadOnlyList<AppliedModifierEffect> coarse = stalled.Advance(TimeSpan.FromSeconds(4.2)).Effects;

        static TilePosition[] Landed(IEnumerable<AppliedModifierEffect> effects) =>
            [.. effects.Where(effect => effect.Trigger == ModifierTrigger.Weather && effect.Applied).Select(effect => ((PlaceModifierEffect)effect.Effect).Position)];
        Landed(coarse).Should().HaveCount(3).And.Equal(Landed(fine));
        stalled.Board.Count(LavaModifier.ModifierId).Should().Be(3, "no lava bomb landed on another's lava");
    }

    [Fact]
    public void AThunderstorm_Strikes2To4Times_EachStrikeMakingALightningTile()
    {
        int[] strikes = [
            .. Enumerable.Range(1, 12).Select(seed =>
            {
                ArcadeSession session = Session(WeatherKind.Thunderstorm, at: 2, seed: seed);
                return BombTileTests.Play(session, TimeSpan.FromSeconds(8.1)).Count(effect => effect.Trigger == ModifierTrigger.Weather
                    && effect.Effect is PlaceModifierEffect { ModifierId: LightningModifier.ModifierId });
            })
        ];

        strikes.Should().AllSatisfy(count => count.Should().BeInRange(2, 4));
        strikes.Distinct().Should().HaveCountGreaterThan(1, "the number of strikes is drawn per storm");
    }

    [Fact]
    public void TheSameSeedAndMoves_GiveTheSameWeather_AndAnotherSeedOther()
    {
        static string Play(ulong seed)
        {
            ArcadeSessionRules rules = ArcadeSessionTests.Level(timer: 90) with
            {
                Weather = [new(WeatherKind.Blizzard, TimeSpan.FromSeconds(2)), new(WeatherKind.Eruption, TimeSpan.FromSeconds(20)), new(WeatherKind.Thunderstorm, TimeSpan.FromSeconds(30))],
            };
            var dictionary = new TrieDictionaryProvider();
            var session = new ArcadeSession(rules, new BoardSeed(seed), dictionary, new BoardSolver(dictionary, NullLogger<BoardSolver>.Instance));
            BombTileTests.Play(session, TimeSpan.FromSeconds(40));
            return string.Join(" ", session.Board.Tiles.Select(tile => tile.Face + ":" + tile.Modifier?.Id));
        }

        Play(7).Should().Be(Play(7)).And.NotBe(Play(8));
    }

    [Fact]
    public void AnEventThatChangesTheBoard_PutsTheLitHintOut()
    {
        var dictionary = new TrieDictionaryProvider();
        dictionary.LoadWords(["TAV", "PAN", "SANE", "NINE"]);
        ArcadeSession session = Session(WeatherKind.Eruption, at: 2, dictionary: dictionary);
        session.LightHint().Should().NotBeNull();
        session.Advance(TimeSpan.FromSeconds(1.9));
        ArcadeHint? beforeTheBombs = session.LitHint;

        session.Advance(TimeSpan.FromSeconds(0.2));

        beforeTheBombs.Should().NotBeNull("an announcement changes nothing");
        session.LitHint.Should().BeNull("lava landing on the board may break the hint's path");
    }

    [Fact]
    public void AnEndlessWave_BringsItsWeather_FromTheWavesStart()
    {
        var rules = new ArcadeSessionRules
        {
            Mode = ArcadeMode.Endless,
            Board = GameMode.Standard,
            StartTime = TimeSpan.FromSeconds(90),
            WaveLength = TimeSpan.FromSeconds(20),
            WaveSpawns = [new EndlessWave(2, []) { Weather = [new(WeatherKind.Eruption, TimeSpan.FromSeconds(5))] }],
        };
        var dictionary = new TrieDictionaryProvider();
        var session = new ArcadeSession(rules, new BoardSeed(42), dictionary, new BoardSolver(dictionary, NullLogger<BoardSolver>.Instance));
        var started = new List<TimeSpan>();

        for (int i = 0; i < 1000; i++)
        {
            ArcadeTick tick = session.Advance(TimeSpan.FromMilliseconds(50));
            started.AddRange(tick.Weather.Where(notice => notice.Phase == WeatherPhase.Started).Select(_ => session.Timer.Elapsed));
        }

        started.Should().HaveCount(2, "waves 2 and 3 each bring the eruption (a wave without a table keeps the last one's)");
        started[0].Should().BeCloseTo(TimeSpan.FromSeconds(25), TimeSpan.FromMilliseconds(50), "5 s into wave 2");
        started[1].Should().BeCloseTo(TimeSpan.FromSeconds(45), TimeSpan.FromMilliseconds(50));
    }

    // The modifiers on the tiles a word's cascade dropped in, read as it lands.
    private static string?[] NewTiles(ArcadeSession session, ArcadeWordResult result) =>
        [.. result.Cascade.Drops.Select(drop => session.Board.Tiles.Single(tile => tile.Id == drop.TileId).Modifier?.Id)];

    private static ArcadeSession Session(WeatherKind kind, int at, ArcadeTuning? tuning = null, TrieDictionaryProvider? dictionary = null, int seed = 42)
    {
        dictionary ??= new TrieDictionaryProvider();
        ArcadeSessionRules rules = ArcadeSessionTests.Level(timer: 90) with
        {
            Tuning = tuning ?? ArcadeTuning.Shipped,
            Weather = [new(kind, TimeSpan.FromSeconds(at))],
        };
        return new ArcadeSession(rules, new BoardSeed((ulong)seed), dictionary, new BoardSolver(dictionary, NullLogger<BoardSolver>.Instance));
    }
}
