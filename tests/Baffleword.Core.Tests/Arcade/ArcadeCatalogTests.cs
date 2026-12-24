// <copyright file="ArcadeCatalogTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Arcade;
using Baffleword.Core.Models;
using Xunit;

/// <summary>
/// The Arcade's content is data. The shipped catalog has the ten approved worlds in order, Verdant Meadow's
/// ten Level Run levels, the Endless rules and the tuning numbers (combo, Fever, the slowed clock, the points' scale); a
/// broken catalog is refused with every problem named at once.
/// </summary>
public sealed class ArcadeCatalogTests
{
    internal const string ValidWorld = """{ "id": "meadow", "name": "Verdant Meadow", "order": 1, "color": "#3FAE5A", "starsToUnlock": 0, "lookId": "verdant-meadow", "levels": [{ "number": 1, "board": "Standard", "seconds": 90, "stars": [100, 200, 300] }] }""";

    // The meadow's two levels: a plain one, then the Mole King's boss level.
    internal const string BossWorld = """{ "id": "meadow", "name": "Verdant Meadow", "order": 1, "color": "#3FAE5A", "starsToUnlock": 0, "lookId": "verdant-meadow", "levels": [{ "number": 1, "board": "Standard", "seconds": 90, "stars": [100, 200, 300] }, { "number": 2, "board": "Standard", "seconds": 150, "boss": "mole-king", "starTimes": [0, 37.5, 75] }] }""";

    internal const string ValidBoss = """{ "id": "mole-king", "name": "Mole King", "world": "meadow", "hp": 6000, "telegraph": 1.5, "bonkDamage": 400, "phases": [{ "countdown": 12, "attacks": [{ "kind": "steal-letters", "count": 1 }] }, { "countdown": 8, "attacks": [{ "kind": "steal-letters", "count": 2 }] }] }""";

    internal const string ValidEndless = """{ "board": "Standard", "startSeconds": 60, "maximumSeconds": 90, "secondsForWords": [{ "length": 3, "seconds": 2 }], "waveSeconds": 60, "drainPerWave": 0.1, "maximumDrain": 2 }""";

    internal const string ValidEconomy = """{ "startingCoins": 100, "coinsPerStar": 10, "endlessPointsPerCoin": 500, "stackCap": 5, "loadoutSlots": 3, "shop": { "stock": 1, "dealPercentOff": 40, "dealRounding": 5 }, "consumables": [{ "id": "hint", "name": "Hint", "effect": "hint", "seconds": 0, "price": 30, "icon": "hint", "description": "Lights a word." }] }""";

    private const string ValidCombo = """ "combo": { "maximumSteps": 8, "stepHundredths": 25, "invalidWordSteps": 2, "windowSeconds": 4, "drainSeconds": 1, "warmSteps": 3, "hotSteps": 6 },""";

    private const string ValidTiles = """ "tiles": { "clockSeconds": 5, "coinTileCoins": 10, "gemFullBankCoins": 25, "maximumIceLayers": 3, "vineSpreadSeconds": 8, "vineMaximumShare": 0.65, "overgrownClearShare": 0.6, "avalancheTiles": 5, "bombFuseSeconds": 10, "bombFastSeconds": 3, "bombFastRate": 2, "bombDefusePoints": 200, "bombPenaltySeconds": 5, "bombChainSeconds": 0.3, "bombCloseCallSeconds": 1, "chainReactionBombs": 3, "explosionRunBombs": 9, "lavaBurnSeconds": 6, "burnSeconds": 2, "ashClearTiles": 6, "lightningChargeSeconds": 10, "lightningChainPoints": 50, "longChainTiles": 5, "stunSeconds": 3, "pearlSeconds": 8, "drainWordLength": 5, "freshFlipSeconds": 10, "flippedTileWordTiles": 3, "spinnerSeconds": 3, "fadeSeconds": 4 }, "weather": { "announceSeconds": 2, "goldenHourSeconds": 10, "goldenHourCoinChance": 0.3, "blizzardSeconds": 12, "blizzardFrostSeconds": 3, "eruptionSeconds": 4, "eruptionBombs": 3, "thunderstormSeconds": 6, "thunderstormFewestStrikes": 2, "thunderstormMostStrikes": 4, "windGustSeconds": 1, "floodSeconds": 36, "floodRiseSeconds": 12, "turnAnnounceSeconds": 3, "boardTurnSeconds": 1 }""";

    private const string ValidTuning = "{" + ValidCombo + """ "fever": { "multiplier": 2, "wordLength": 7, "seconds": 10 }, "slowedClockRate": 0.5, "pointsPerTournamentPoint": 100, "rarityPointsPerTierSquared": 10,""" + ValidTiles + " }";

    [Fact]
    public void TheShippedCatalog_HasTheTwelveApprovedWorlds_InOrder_WithRisingUnlocks()
    {
        ArcadeCatalog catalog = ArcadeCatalog.Default;

        catalog.Worlds.Select(world => world.Id).Should().Equal(
            "meadow", "glacier", "caldera", "storm", "sands", "foundry", "library", "void", "neon", "jungle", "atlantis", "amusement");
        string[] names =
        [
            "Verdant Meadow", "Glacier Peaks", "Ember Caldera", "Storm Coast", "Shifting Sands", "Clockwork Foundry",
            "Arcane Library", "Starfall Void", "Neon Arcade", "Emerald Jungle", "Undersea / Atlantis", "Amusement Park",
        ];
        catalog.Worlds.Select(world => world.Name).Should().Equal(names);
        catalog.Worlds.Select(world => world.Order).Should().Equal(Enumerable.Range(1, 12));
        catalog.Worlds.Select(world => world.StarsToUnlock).Should().Equal(0, 18, 36, 54, 72, 90, 108, 126, 144, 162, 180, 198);
        catalog.Worlds[0].Color.Should().Be("#3FAE5A", "the world's color is its badge enamel (ACHIEVEMENTS.md)");
        catalog.Worlds.Select(world => world.LookId).Should().Equal(
            ["verdant-meadow", "glacier-peaks", "ember-caldera", "storm-coast", "shifting-sands", "clockwork-foundry", "arcane-library", "starfall-void", "neon-arcade", "emerald-jungle", "undersea-atlantis", "amusement-park"],
            "each world's look id is its name in the look-id form, as the title screen and the world looks name it");
    }

    [Fact]
    public void TheShippedCatalog_PlaysVerdantMeadowsTenLevels_WithTheirM7Tiles()
    {
        ArcadeWorld meadow = ArcadeCatalog.Default.GetWorld("meadow");

        meadow.IsPlayable.Should().BeTrue();
        meadow.Levels.Select(level => level.Number).Should().Equal(Enumerable.Range(1, 11), "ten levels, then the boss level");
        meadow.Levels.Take(10).Should().AllSatisfy(level =>
        {
            level.Board.Should().Be(GameMode.Standard);
            level.StarScores.Should().HaveCount(3).And.BeInAscendingOrder();
            level.MinimumWords.Should().Be(12);
        });
        meadow.Levels.Take(10).Select(level => level.Target).Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();
        meadow.Levels[0].Timer.Should().Be(TimeSpan.FromSeconds(100));
        meadow.Levels[0].Spawns.Should().BeEmpty("level 1 is plain letters");
        meadow.Levels[1].Spawns.Select(spawn => spawn.ModifierId).Should().Equal(GoldModifier.ModifierId, CoinModifier.ModifierId);
        meadow.Levels[4].Spawns.Select(spawn => spawn.ModifierId).Should().Equal(
            GoldModifier.ModifierId, WildcardModifier.ModifierId, CoinModifier.ModifierId, VineModifier.ModifierId);
        meadow.Levels[9].Spawns.Select(spawn => spawn.ModifierId).Should().Equal(
            GoldModifier.ModifierId, WildcardModifier.ModifierId, CoinModifier.ModifierId, ClockModifier.ModifierId, VineModifier.ModifierId);
        meadow.Levels.Take(10).SelectMany(level => level.Spawns).Select(spawn => spawn.ModifierId).Should().NotContain(
            [FrozenModifier.ModifierId, GemModifier.ModifierId], "ice and Gems are Glacier Peaks' tiles");
        meadow.MaximumStars.Should().Be(33, "ten levels and the boss level, three stars each");
    }

    [Fact]
    public void TheShippedCatalog_PlaysGlacierPeaksTenLevels_WithItsIceGemsClocksAndBlizzards_AndTheFullRoster()
    {
        ArcadeWorld glacier = ArcadeCatalog.Default.GetWorld("glacier");

        glacier.IsPlayable.Should().BeTrue();
        glacier.Levels.Select(level => level.Number).Should().Equal(Enumerable.Range(1, 11), "ten levels, then the boss level");
        glacier.Levels.Take(10).Should().AllSatisfy(level =>
        {
            level.Board.Should().Be(GameMode.Standard);
            level.StarScores.Should().HaveCount(3).And.BeInAscendingOrder();
            level.MinimumWords.Should().Be(12);
            level.Spawns.Should().Contain(spawn => spawn.ModifierId == FrozenModifier.ModifierId, "every Glacier level has ice");
        });
        glacier.Levels.Take(10).Select(level => level.Target).Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();
        glacier.Levels.Take(10).Select(level => level.Timer.TotalSeconds).Should().BeInDescendingOrder();
        glacier.Levels[0].Target.Should().BeGreaterThan(ArcadeCatalog.Default.GetWorld("meadow").Levels[0].Target, "each world starts above the one before");
        glacier.Levels[0].Spawns.Single().Charges.Should().Be(0, "level 1's ice is one layer");
        glacier.Levels[9].Spawns.Single(spawn => spawn.ModifierId == FrozenModifier.ModifierId).Charges.Should().Be(3);
        glacier.Levels.Take(10).SelectMany(level => level.Spawns).Select(spawn => spawn.ModifierId).Should().Contain([GemModifier.ModifierId, ClockModifier.ModifierId]);
        glacier.Levels.Take(4).Should().AllSatisfy(level => level.Weather.Should().BeEmpty());
        glacier.Levels[4].Weather.Select(w => w.Kind).Should().Equal(WeatherKind.Aurora);
        glacier.Levels.Skip(5).Take(5).Should().AllSatisfy(level => level.Weather.Should().Contain(w => w.Kind == WeatherKind.Blizzard));
        glacier.Levels.Skip(5).Take(5).Should().AllSatisfy(level => level.Weather.Should().NotBeEmpty(), "levels 6 to 10; the boss brings its own attacks");
        ArcadeCatalog.Default.Worlds.Should().AllSatisfy(world => world.IsPlayable.Should().BeTrue());
    }

    [Theory]
    [InlineData("caldera", "glacier", new[] { "bomb", "lava", "opal" }, new[] { WeatherKind.Eruption, WeatherKind.GoldenHour, WeatherKind.BoardTurn, WeatherKind.Heatwave })]
    [InlineData("storm", "caldera", new[] { "lightning", "pearl" }, new[] { WeatherKind.Thunderstorm, WeatherKind.WindGust, WeatherKind.Flood, WeatherKind.BoardTurn, WeatherKind.Tornado })]
    public void TheShippedCatalog_PlaysEmberCalderasAndStormCoastsTenLevels_OnTheirTables(string worldId, string previousId, string[] tiles, WeatherKind[] weather)
    {
        ArcadeWorld world = ArcadeCatalog.Default.GetWorld(worldId);
        ArcadeWorld previous = ArcadeCatalog.Default.GetWorld(previousId);

        world.IsPlayable.Should().BeTrue();
        world.Levels.Select(level => level.Number).Should().Equal(Enumerable.Range(1, 11), "ten levels, then the boss level");
        world.Levels.Take(10).Select(level => level.Board).Should().Equal(
            [.. Enumerable.Repeat(GameMode.Standard, 5), .. Enumerable.Repeat(GameMode.BigBoard, 5)], "levels 6 to 10 play on the Big Board, which the flood needs");
        world.Levels.Take(10).Select(level => level.Timer.TotalSeconds).Should().Equal(100, 100, 95, 95, 90, 90, 90, 85, 85, 80);
        world.Levels.Take(10).Should().AllSatisfy(level =>
        {
            level.StarScores.Should().HaveCount(3).And.BeInAscendingOrder();
            level.MinimumWords.Should().Be(12);
        });
        world.Levels.Take(10).Select(level => level.Target).Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();
        world.Levels[0].Target.Should().BeGreaterThan(previous.Levels[4].Target, "each world starts a little above the previous world's middle");
        world.Levels.Take(10).SelectMany(level => level.Spawns).Select(spawn => spawn.ModifierId).Distinct().Should().Contain(tiles);
        world.Levels[0].Spawns.Select(spawn => spawn.ModifierId).Should().Contain(tiles[0], "level 1 brings the world's own tile");
        world.Levels.Take(10).SelectMany(level => level.Weather).Select(scheduled => scheduled.Kind).Distinct().Should().BeEquivalentTo(weather);
        world.Levels[9].Weather.Should().HaveCountGreaterThan(1, "the last levels bring their weather more than once");
        world.MaximumStars.Should().Be(33, "ten levels and the boss level, three stars each");
    }

    [Theory]
    [InlineData("caldera")]
    [InlineData("storm")]
    public void EmbersAndStormsLevels8To10_AddSpinnerFadingAndLocked_OneALevel(string worldId)
    {
        ArcadeWorld world = ArcadeCatalog.Default.GetWorld(worldId);
        string[] tricks = [SpinnerModifier.ModifierId, FadingModifier.ModifierId, LockedModifier.ModifierId];

        string[][] brought = [.. world.Levels.Take(10).Select(level => level.Spawns.Select(spawn => spawn.ModifierId).Intersect(tricks).ToArray())];

        brought.Take(7).Should().AllSatisfy(level => level.Should().BeEmpty("the tricks come late"));
        brought[7].Should().Equal(SpinnerModifier.ModifierId);
        brought[8].Should().Equal(SpinnerModifier.ModifierId, FadingModifier.ModifierId);
        brought[9].Should().Equal(tricks);
        world.Levels.Take(10).SelectMany(level => level.Weather).Should().ContainSingle(scheduled => scheduled.Kind == WeatherKind.BoardTurn, "one late level turns the board");
    }

    [Fact]
    public void EndlesssLaterWaves_BringTheTricksAndTheBoardTurn_ThenEveryTileAndMostEvents()
    {
        ArcadeSessionRules rules = ArcadeSessionRules.ForEndless(ArcadeCatalog.Default.Endless);
        string[] Tiles(int wave) => [.. rules.SpawnsFor(wave).Select(spawn => spawn.ModifierId)];
        WeatherKind[] Events(int wave) => [.. rules.WeatherFor(wave).Select(scheduled => scheduled.Kind)];
        string[] every = [
            .. ModifierCatalog.Default.All.Where(modifier => modifier is not (CampaignTile or AdventureTile)).Select(modifier => modifier.Id)
                .Except([WildcardModifier.ModifierId, GoldModifier.ModifierId, BurningModifier.ModifierId, AshModifier.ModifierId, StunnedModifier.ModifierId, HoleModifier.ModifierId, FlamingModifier.ModifierId])
        ];

        Tiles(8).Should().NotContain([SpinnerModifier.ModifierId, FadingModifier.ModifierId, LockedModifier.ModifierId], "the tricks come after the middle waves");
        Tiles(9).Should().Contain([SpinnerModifier.ModifierId, FadingModifier.ModifierId], "wave 9 brings the Spinner and the Fading tile").And.NotContain(LockedModifier.ModifierId);
        Events(9).Should().Contain(WeatherKind.BoardTurn);
        Tiles(10).Should().Contain(LockedModifier.ModifierId);
        Events(10).Should().Contain(WeatherKind.BoardTurn);
        Tiles(11).Should().Contain(every, "the last table brings every M7 tile");
        Events(11).Should().BeEquivalentTo(
            [WeatherKind.GoldenHour, WeatherKind.Blizzard, WeatherKind.Eruption, WeatherKind.Thunderstorm, WeatherKind.WindGust, WeatherKind.BoardTurn],
            "every event but the flood, which stays wave 7's alone so a long run is never drowned for good");
        Enumerable.Range(8, 4).Select(rules.DrainFor).Should().BeInAscendingOrder().And.OnlyHaveUniqueItems("the clock still drains faster by wave");
    }

    [Fact]
    public void TheShippedCatalog_HasGoldenHourOnVerdantMeadowFromLevel6()
    {
        ArcadeWorld meadow = ArcadeCatalog.Default.GetWorld("meadow");

        meadow.Levels.Take(5).Should().AllSatisfy(level => level.Weather.Should().BeEmpty());
        meadow.Levels.Skip(5).Take(5).Should().AllSatisfy(level => level.Weather.Should().Contain(w => w.Kind == WeatherKind.GoldenHour));
        meadow.Levels.Skip(5).Take(5).Should().AllSatisfy(level => level.Weather.Should().NotBeEmpty(), "levels 6 to 10; the boss brings its own attacks");
    }

    [Fact]
    public void EndlesssMiddleWaves_BringBombsLavaLightningTheFloodTheWindAndTheWeather()
    {
        EndlessDefinition endless = ArcadeCatalog.Default.Endless;
        ArcadeSessionRules rules = ArcadeSessionRules.ForEndless(endless);

        endless.Waves.Select(wave => wave.FromWave).Should().Equal(Enumerable.Range(2, 18));
        rules.WeatherFor(1).Should().BeEmpty("the first wave is calm");
        rules.SpawnsFor(4).Select(spawn => spawn.ModifierId).Should().Contain(BombModifier.ModifierId);
        rules.WeatherFor(4).Select(scheduled => scheduled.Kind).Should().Equal(WeatherKind.GoldenHour);
        rules.SpawnsFor(5).Select(spawn => spawn.ModifierId).Should().Contain(LavaModifier.ModifierId);
        rules.WeatherFor(5).Select(scheduled => scheduled.Kind).Should().Equal(WeatherKind.Blizzard, WeatherKind.Eruption);
        rules.SpawnsFor(6).Select(spawn => spawn.ModifierId).Should().Contain([LightningModifier.ModifierId, PearlModifier.ModifierId, FireOpalModifier.ModifierId]);
        rules.WeatherFor(6).Select(scheduled => scheduled.Kind).Should().Equal(WeatherKind.Thunderstorm, WeatherKind.WindGust);
        rules.WeatherFor(7).Select(scheduled => scheduled.Kind).Should().Equal(WeatherKind.Flood, WeatherKind.WindGust, WeatherKind.Thunderstorm);
        rules.WeatherFor(20).Should().Equal(rules.WeatherFor(12), "the eight regional waves repeat after wave 19");
        endless.Waves.SelectMany(wave => wave.Weather).Should().AllSatisfy(scheduled =>
            (scheduled.At + ArcadeTuning.Shipped.Weather.LengthOf(scheduled.Kind)).Should().BeLessThanOrEqualTo(endless.WaveLength, "each event ends inside its wave"));
    }

    [Theory]
    [InlineData("""[{ "event": "moonquake", "at": 20 }]""", "World 'meadow' level 1: the weather 'moonquake' is unknown.")]
    [InlineData("""[{ "event": "eruption", "at": 1 }]""", "World 'meadow' level 1: the eruption at 1 s must start at least 2 s in and end by 90 s.")]
    [InlineData("""[{ "event": "blizzard", "at": 80 }]""", "World 'meadow' level 1: the blizzard at 80 s must start at least 2 s in and end by 90 s.")]
    [InlineData("""[{ "event": "blizzard", "at": 20 }, { "event": "eruption", "at": 33 }]""", "World 'meadow' level 1: the eruption at 33 s is announced before the event before it ends.")]
    public void ALevelsWeather_IsRefused_WhenTheEventIsUnknown_OrOutsideTheLevel_OrOverlapping(string weather, string expected)
    {
        string json = Catalog(ValidWorld.Replace("\"stars\": [100, 200, 300] }", "\"stars\": [100, 200, 300], \"weather\": " + weather + " }", StringComparison.Ordinal), ValidEndless);
        json.Should().NotBe(Catalog(ValidWorld, ValidEndless), "the test adds the weather");

        Action load = () => ArcadeCatalog.Parse(json, ModifierCatalog.Default);

        load.Should().Throw<InvalidDataException>().Which.Message.Should().Contain(expected);
    }

    [Fact]
    public void AValidLevelsWeather_Loads_InItsOrder()
    {
        string json = Catalog(ValidWorld.Replace("\"stars\": [100, 200, 300] }", "\"stars\": [100, 200, 300], \"weather\": [{ \"event\": \"blizzard\", \"at\": 20 }, { \"event\": \"wind-gust\", \"at\": 34 }] }", StringComparison.Ordinal), ValidEndless);

        ArcadeLevelDefinition level = ArcadeCatalog.Parse(json, ModifierCatalog.Default).GetWorld("meadow").Levels.Single();

        level.Weather.Should().Equal(new WeatherSchedule(WeatherKind.Blizzard, TimeSpan.FromSeconds(20)), new WeatherSchedule(WeatherKind.WindGust, TimeSpan.FromSeconds(34)));
        ArcadeSessionRules.ForLevel(level).Weather.Should().BeSameAs(level.Weather);
    }

    [Fact]
    public void TheShippedCatalog_HasTheTilesAndTheWeathersFirstPassTuning()
    {
        ArcadeCatalog.Default.Tuning.Tiles.Should().Be(new TileTuning
        {
            ClockTime = TimeSpan.FromSeconds(5),
            CoinTileCoins = 10,
            GemFullBankCoins = 25,
            MaximumIceLayers = 3,
            VineSpreadInterval = TimeSpan.FromSeconds(8),
            VineMaximumShare = 0.65,
            OvergrownClearShare = 0.6,
            AvalancheTiles = 5,
            BombFuse = TimeSpan.FromSeconds(10),
            BombFastFuse = TimeSpan.FromSeconds(3),
            BombFastRate = 2,
            BombDefusePoints = 200,
            BombPenalty = TimeSpan.FromSeconds(5),
            BombChainDelay = TimeSpan.FromSeconds(0.3),
            BombCloseCall = TimeSpan.FromSeconds(1),
            ChainReactionBombs = 3,
            ExplosionRunBombs = 9,
            LavaBurnInterval = TimeSpan.FromSeconds(6),
            BurnTime = TimeSpan.FromSeconds(2),
            AshClearTiles = 6,
            LightningCharge = TimeSpan.FromSeconds(10),
            LightningChainPoints = 50,
            LongChainTiles = 5,
            StunTime = TimeSpan.FromSeconds(3),
            PearlTime = TimeSpan.FromSeconds(8),
            DrainWordLength = 5,
            FreshFlipTime = TimeSpan.FromSeconds(10),
            FlippedTileWordTiles = 3,
            SpinnerInterval = TimeSpan.FromSeconds(3),
            FadeTime = TimeSpan.FromSeconds(4),
        });
        ArcadeCatalog.Default.Tuning.Weather.Should().Be(new WeatherTuning
        {
            AnnounceLead = TimeSpan.FromSeconds(2),
            GoldenHourTime = TimeSpan.FromSeconds(10),
            GoldenHourCoinChance = 0.3,
            BlizzardTime = TimeSpan.FromSeconds(12),
            BlizzardFrostInterval = TimeSpan.FromSeconds(3),
            EruptionTime = TimeSpan.FromSeconds(4),
            EruptionBombs = 3,
            ThunderstormTime = TimeSpan.FromSeconds(6),
            ThunderstormFewestStrikes = 2,
            ThunderstormMostStrikes = 4,
            WindGustTime = TimeSpan.FromSeconds(1),
            FloodTime = TimeSpan.FromSeconds(24),
            FloodRiseInterval = TimeSpan.FromSeconds(12),
            BoardTurnLead = TimeSpan.FromSeconds(3),
            BoardTurnTime = TimeSpan.FromSeconds(1),
        });
    }

    [Fact]
    public void EndlessWaves_SwitchTheSpawnTable_AndAreRefusedWhenTheyDontRiseFromWave2()
    {
        string waves = ValidEndless.Replace(
            "\"maximumDrain\": 2 }",
            "\"maximumDrain\": 2, \"waves\": [{ \"from\": 2, \"spawns\": [{ \"modifier\": \"vine\", \"chance\": 0.1, \"maximum\": 2 }] }, { \"from\": 4, \"spawns\": [{ \"modifier\": \"frozen\", \"chance\": 0.2, \"maximum\": 3, \"charges\": 2 }] }] }",
            StringComparison.Ordinal);
        waves.Should().NotBe(ValidEndless);

        EndlessDefinition endless = ArcadeCatalog.Parse(Catalog(ValidWorld, waves), ModifierCatalog.Default).Endless;
        ArcadeSessionRules rules = ArcadeSessionRules.ForEndless(endless);

        endless.Waves.Select(wave => wave.FromWave).Should().Equal(2, 4);
        rules.SpawnsFor(1).Should().BeSameAs(endless.Spawns);
        rules.SpawnsFor(2).Single().ModifierId.Should().Be(VineModifier.ModifierId);
        rules.SpawnsFor(3).Should().BeSameAs(rules.SpawnsFor(2), "a wave without a table of its own keeps the last one");
        rules.SpawnsFor(9).Single().Should().Be(new ModifierSpawn(FrozenModifier.ModifierId, 0.2, 3, 2));

        string falling = waves.Replace("\"from\": 4", "\"from\": 2", StringComparison.Ordinal);
        Action load = () => ArcadeCatalog.Parse(Catalog(ValidWorld, falling), ModifierCatalog.Default);
        load.Should().Throw<InvalidDataException>().Which.Message.Should().Contain("Endless: the waves' tables must start on rising waves from 2; entry 2 starts on wave 2.");
    }

    [Fact]
    public void TheShippedCatalog_HasTheEndlessRules()
    {
        EndlessDefinition endless = ArcadeCatalog.Default.Endless;

        endless.Board.Should().Be(GameMode.Standard);
        endless.StartTime.Should().Be(TimeSpan.FromSeconds(60));
        endless.MaximumTime.Should().Be(TimeSpan.FromSeconds(90));
        endless.TimeForWords.Select(entry => (entry.Length, entry.Time.TotalSeconds)).Should().Equal((3, 2.0), (4, 3.0), (5, 4.0), (6, 6.0), (7, 8.0), (8, 10.0));
        endless.WaveLength.Should().Be(TimeSpan.FromSeconds(60));
        endless.DrainPerWave.Should().Be(0.15);
        endless.MaximumDrain.Should().Be(2.5, "the later waves (C) still drain faster, up to wave 11");
        endless.Spawns.Select(spawn => spawn.ModifierId).Should().Equal(
            GoldModifier.ModifierId, WildcardModifier.ModifierId, CoinModifier.ModifierId, ClockModifier.ModifierId);
        endless.Waves.Select(wave => wave.FromWave).Should().StartWith([2, 3]);
        endless.Waves[0].Spawns.Select(spawn => spawn.ModifierId).Should().Contain([VineModifier.ModifierId, FrozenModifier.ModifierId]);
        endless.Waves[1].Spawns.Select(spawn => spawn.ModifierId).Should().Contain(GemModifier.ModifierId);
    }

    [Fact]
    public void TheShippedCatalog_HasTheFirstPassTuning()
    {
        ArcadeTuning tuning = ArcadeCatalog.Default.Tuning;

        tuning.Combo.Should().Be(new ComboTuning
        {
            MaximumSteps = 8,
            HundredthsPerStep = 25,
            InvalidWordPenalty = 2,
            Window = TimeSpan.FromSeconds(4),
            DrainInterval = TimeSpan.FromSeconds(1),
            WarmSteps = 3,
            HotSteps = 6,
        });
        tuning.Fever.Should().Be(new FeverTuning { Multiplier = 2, WordLength = 7, Duration = TimeSpan.FromSeconds(10) });
        (tuning.SlowedClockRate, tuning.PointsPerTournamentPoint, tuning.RarityPointsPerTierSquared).Should().Be((0.5, 100, 10));
        ArcadeTuning.Shipped.Should().BeSameAs(tuning);
    }

    [Theory]
    [InlineData("\"slowedClockRate\": 0.5", "\"slowedClockRate\": 1", "Tuning: a slowed clock must drain above 0 and below 1 times its speed, not 1")]
    [InlineData("\"maximumSteps\": 8", "\"maximumSteps\": 0", "Tuning: the combo meter needs at least 1 step worth at least 1 hundredth")]
    [InlineData("\"hotSteps\": 6", "\"hotSteps\": 3", "Tuning: the combo heat steps must rise inside the meter (1 to 8, warm before hot); they are 3 and 3")]
    [InlineData("\"windowSeconds\": 4", "\"windowSeconds\": 0", "Tuning: the combo window and drain interval must be above 0 seconds; they are 0 and 1")]
    [InlineData("\"wordLength\": 7", "\"wordLength\": 2", "Tuning: the word length that starts Fever must be at least 3, not 2")]
    [InlineData("\"seconds\": 10 }", "\"seconds\": 0 }", "Tuning: Fever must last above 0 seconds, not 0")]
    [InlineData("\"multiplier\": 2", "\"multiplier\": 0", "Tuning: Fever's multiplier must be at least 1, not 0")]
    [InlineData("\"pointsPerTournamentPoint\": 100", "\"pointsPerTournamentPoint\": 0", "Tuning: the points per Tournament point must be at least 1, not 0")]
    [InlineData("\"rarityPointsPerTierSquared\": 10", "\"rarityPointsPerTierSquared\": -1", "Tuning: the rarity points per tier squared can't be negative (-1)")]
    [InlineData(ValidCombo, "", "Tuning: the combo meter's numbers are missing")]
    [InlineData("\"clockSeconds\": 5", "\"clockSeconds\": 0", "Tuning, tiles: a Clock must add above 0")]
    [InlineData("\"coinTileCoins\": 10", "\"coinTileCoins\": 0", "Tuning, tiles: a Coin tile must give at least 1 coin, not 0")]
    [InlineData("\"maximumIceLayers\": 3", "\"maximumIceLayers\": 4", "Tuning, tiles: ice must have from 1 to 3 layers at most, not 4")]
    [InlineData("\"vineMaximumShare\": 0.65", "\"vineMaximumShare\": 1.5", "Tuning, tiles: vines must be able to cover above 0 and at most all of the board, not 1.5")]
    [InlineData("\"avalancheTiles\": 5", "\"avalancheTiles\": 1", "Tuning, tiles: an avalanche must free at least 2 tiles, not 1")]
    [InlineData("\"bombFastRate\": 2", "\"bombFastRate\": 0.5", "Tuning, tiles: a bomb's fuse must burn 1 to 4 times as fast in its last seconds, not 0.5")]
    [InlineData(ValidTiles, " \"tiles\": null", "Tuning: the tiles' tuning is missing")]
    public void ABrokenTuning_IsRefused_NamingWhatIsWrong(string valid, string broken, string expected)
    {
        string tuning = ValidTuning.Replace(valid, broken, StringComparison.Ordinal);
        tuning.Should().NotBe(ValidTuning, "the test breaks the tuning");

        Action load = () => ArcadeCatalog.Parse(Catalog(ValidWorld, ValidEndless, tuning: tuning), ModifierCatalog.Default);

        load.Should().Throw<InvalidDataException>().Which.Message.Should().Contain(expected);
    }

    [Fact]
    public void ACatalogWithoutTuning_IsRefused()
    {
        Action load = () => ArcadeCatalog.Parse(Catalog(ValidWorld, ValidEndless, tuning: null), ModifierCatalog.Default);

        load.Should().Throw<InvalidDataException>().Which.Message.Should().Contain("The arcade catalog has no tuning.");
    }

    // Worlds 1 to 4 each end in a boss level, their eleventh, with the boss, its HP, timer, star times and attacks
    // per phase as the plan tables them.
    [Theory]
    [InlineData("meadow", "mole-king", "Mole King", 6000, 1.5, "StealLetters", "StealLetters")]
    [InlineData("glacier", "ice-dragon", "Ice Dragon", 8000, 1.5, "FreezeColumn", "FreezeColumn")]
    [InlineData("caldera", "fire-dragon", "Fire Dragon", 10000, 3, "Burn", "Burn")]
    [InlineData("storm", "thunderbird", "Thunderbird", 12000, 1.5, "Strike,Flood,Gust", "Strike,Flood,Gust")]
    public void TheShippedWorlds1To4_EndInTheirBossLevel_AsTabled(string worldId, string bossId, string name, int hp, double telegraph, string phaseOne, string phaseTwo)
    {
        ArcadeWorld world = ArcadeCatalog.Default.GetWorld(worldId);
        ArcadeLevelDefinition last = world.Levels[^1];

        world.Levels.Should().HaveCount(11, "ten levels and a boss level");
        world.Levels.Take(10).Should().AllSatisfy(level => level.Boss.Should().BeNull());
        BossDefinition boss = last.Boss!;
        (boss.Id, boss.Name, boss.World, boss.Hp, boss.Telegraph).Should().Be((bossId, name, worldId, hp, TimeSpan.FromSeconds(telegraph)));
        last.Timer.Should().Be(TimeSpan.FromSeconds(150));
        last.StarTimes.Should().Equal(TimeSpan.Zero, TimeSpan.FromSeconds(37.5), TimeSpan.FromSeconds(75));
        boss.Phases.Select(phase => phase.Countdown).Should().Equal(TimeSpan.FromSeconds(12), TimeSpan.FromSeconds(8));
        string.Join(",", boss.Phases[0].Attacks.Select(attack => attack.Kind)).Should().Be(phaseOne);
        string.Join(",", boss.Phases[1].Attacks.Select(attack => attack.Kind)).Should().Be(phaseTwo);
    }

    [Fact]
    public void TheShippedBosses_GetStrongerInPhase2_AsTabled()
    {
        static BossDefinition Boss(string world) => ArcadeCatalog.Default.GetWorld(world).Levels[^1].Boss!;

        Boss("meadow").Phases.Select(phase => phase.Attacks[0].Count).Should().Equal([1, 2], "one letter, then two");
        Boss("meadow").BonkDamage.Should().Be(400);
        Boss("glacier").Phases.Select(phase => phase.Attacks[0].Layers).Should().Equal([2, 3], "two layers, then three");
        Boss("caldera").Phases.Select(phase => (phase.Attacks[0].Rows, phase.Attacks[0].Columns)).Should().Equal([(1, 0), (1, 1)], "a row, then a row and a column");
        (Boss("caldera").InterruptLetters, Boss("caldera").InterruptDamage, Boss("caldera").FlameTime, Boss("caldera").FlameBonus).Should().Be((7, 800, TimeSpan.FromSeconds(5), 100));
        Boss("storm").Phases.Select(phase => phase.AttacksPerCountdown).Should().Equal([1, 2], "two attacks a countdown in phase 2");
    }

    [Fact]
    public void ABossLevel_WithItsBoss_IsRead()
    {
        ArcadeCatalog catalog = ArcadeCatalog.Parse(Catalog(BossWorld, ValidEndless, bosses: ValidBoss), ModifierCatalog.Default);

        ArcadeLevelDefinition level = catalog.GetWorld("meadow").Levels[1];
        (level.Boss!.Id, level.Boss.PhaseTwoHp, level.StarScores.Count, level.Target).Should().Be(("mole-king", 3000, 0, 0));
        level.StarsForTimeLeft(TimeSpan.FromSeconds(10)).Should().Be(1);
        level.StarsForTimeLeft(TimeSpan.FromSeconds(37.5)).Should().Be(2);
        level.StarsForTimeLeft(TimeSpan.FromSeconds(80)).Should().Be(3);
    }

    [Theory]
    [InlineData("\"boss\": \"mole-king\"", "\"boss\": \"kraken\"", "World 'meadow' level 2: the boss 'kraken' is unknown.")]
    [InlineData("\"kind\": \"steal-letters\", \"count\": 1", "\"kind\": \"earthquake\"", "Boss 'mole-king' phase 1: the attack 'earthquake' is unknown.")]
    [InlineData("\"hp\": 6000", "\"hp\": 0", "Boss 'mole-king': its HP must be above zero, not 0.")]
    [InlineData("\"name\": \"Mole King\"", "\"name\": \" \"", "Boss 'mole-king' needs a name and a world.")]
    [InlineData("\"kind\": \"steal-letters\", \"count\": 1", "\"kind\": \"steal-letters\", \"count\": -1", "Boss 'mole-king' phase 1: the attack 'steal-letters' needs a count of at least 1, and layers to freeze or rows and columns to burn.")]
    [InlineData("\"kind\": \"steal-letters\", \"count\": 1", "\"kind\": \"burn\"", "Boss 'mole-king' phase 1: the attack 'burn' needs a count of at least 1, and layers to freeze or rows and columns to burn.")]
    [InlineData("\"countdown\": 12", "\"countdown\": 12, \"perCountdown\": -1", "Boss 'mole-king' phase 1: each countdown brings at least one attack, not -1.")]
    [InlineData("\"countdown\": 8", "\"countdown\": 0", "Boss 'mole-king' phase 2: its countdown must be above zero, not 0 s.")]
    [InlineData("\"telegraph\": 1.5", "\"telegraph\": 1", "Boss 'mole-king': its telegraph must last at least 1.5 s, not 1 s.")]
    [InlineData("\"world\": \"meadow\"", "\"world\": \"glacier\"", "World 'meadow' level 2: the boss 'mole-king' belongs to 'glacier'.")]
    [InlineData("\"starTimes\": [0, 37.5, 75]", "\"starTimes\": [0, 75, 37.5]", "World 'meadow' level 2: a boss level needs three star times, from 0 and rising, under its timer; it has [0, 75, 37.5].")]
    public void ABoss_IsRefused_WhenUnknown_OrItsAttackHpCountdownTelegraphWorldOrStarTimesAreWrong(string from, string to, string expected)
    {
        string json = Catalog(BossWorld, ValidEndless, bosses: ValidBoss);
        string broken = json.Replace(from, to, StringComparison.Ordinal);
        broken.Should().NotBe(json, "the test breaks the catalog");

        Action load = () => ArcadeCatalog.Parse(broken, ModifierCatalog.Default);

        load.Should().Throw<InvalidDataException>().Which.Message.Should().Contain(expected);
    }

    [Fact]
    public void ABossLevel_ThatIsntTheWorldsLast_IsRefused()
    {
        string world = BossWorld.Replace(
            """[{ "number": 1, "board": "Standard", "seconds": 90, "stars": [100, 200, 300] }, { "number": 2, "board": "Standard", "seconds": 150, "boss": "mole-king", "starTimes": [0, 37.5, 75] }]""",
            """[{ "number": 1, "board": "Standard", "seconds": 150, "boss": "mole-king", "starTimes": [0, 37.5, 75] }, { "number": 2, "board": "Standard", "seconds": 90, "stars": [100, 200, 300] }]""",
            StringComparison.Ordinal);
        world.Should().NotBe(BossWorld);

        Action load = () => ArcadeCatalog.Parse(Catalog(world, ValidEndless, bosses: ValidBoss), ModifierCatalog.Default);

        load.Should().Throw<InvalidDataException>().Which.Message.Should().Contain("World 'meadow' level 1: a boss level must be the world's last.");
    }

    [Fact]
    public void ArcadeLevels_AreNumberedAcrossTheLevelRun_WorldAfterWorld()
    {
        string secondWorld = ValidWorld
            .Replace("\"id\": \"meadow\", \"name\": \"Verdant Meadow\", \"order\": 1", "\"id\": \"glacier\", \"name\": \"Glacier Peaks\", \"order\": 2", StringComparison.Ordinal)
            .Replace("\"starsToUnlock\": 0", "\"starsToUnlock\": 3", StringComparison.Ordinal)
            .Replace("\"lookId\": \"verdant-meadow\"", "\"lookId\": \"glacier-peaks\"", StringComparison.Ordinal);
        ArcadeCatalog two = ArcadeCatalog.Parse(Catalog(ValidWorld + ", " + secondWorld, ValidEndless), ModifierCatalog.Default);

        ArcadeCatalog.Default.ArcadeLevelNumber("meadow", 1).Should().Be(1);
        ArcadeCatalog.Default.ArcadeLevelNumber("meadow", 10).Should().Be(10);
        two.ArcadeLevelNumber("glacier", 1).Should().Be(2, "the meadow has one level in this catalog");
        ArcadeCatalog.Default.ArcadeLevelNumber("meadow", 11).Should().Be(11, "the meadow's boss level is its eleventh");
        FluentActions.Invoking(() => ArcadeCatalog.Default.ArcadeLevelNumber("meadow", 12)).Should().Throw<ArgumentOutOfRangeException>();
        ArcadeCatalog.Default.ArcadeLevelNumber("glacier", 1).Should().Be(12, "Glacier Peaks' levels follow the meadow's eleven");
        ArcadeCatalog.Default.ArcadeLevelNumber("caldera", 1).Should().Be(23);
        ArcadeCatalog.Default.ArcadeLevelNumber("storm", 11).Should().Be(44);
        ArcadeCatalog.Default.ArcadeLevelNumber("sands", 1).Should().Be(45);
        ArcadeCatalog.Default.ArcadeLevelNumber("amusement", 11).Should().Be(132);
        FluentActions.Invoking(() => ArcadeCatalog.Default.ArcadeLevelNumber("missing", 1)).Should().Throw<KeyNotFoundException>();
    }

    [Theory]
    [InlineData("starsToUnlock\": 0", "starsToUnlock\": 5", "World 'meadow': the first world is open from the start, so it unlocks with 0 stars, not 5")]
    [InlineData("\"board\": \"Standard\", \"seconds\": 90", "\"board\": \"SuperBoard\", \"seconds\": 90", "World 'meadow' level 1: the board 'SuperBoard' is not an arcade board")]
    [InlineData("\"seconds\": 90", "\"seconds\": 10", "World 'meadow' level 1: the timer must be from 30 to 600 seconds, not 10")]
    [InlineData("[100, 200, 300]", "[100, 90, 300]", "World 'meadow' level 1: a level needs three star scores, above zero and rising; it has [100, 90, 300]")]
    [InlineData("[100, 200, 300]", "[100, 200]", "World 'meadow' level 1: a level needs three star scores, above zero and rising; it has [100, 200]")]
    [InlineData("\"number\": 1", "\"number\": 2", "World 'meadow' level 1: the level numbers must run 1, 2, 3 and so on; this one is numbered 2")]
    [InlineData("\"color\": \"#3FAE5A\"", "\"color\": \"green\"", "World 'meadow': the color 'green' is not #RRGGBB")]
    [InlineData("\"id\": \"meadow\"", "\"id\": \"Meadow\"", "World 'Meadow': the id must be lower-case letters")]
    [InlineData("\"lookId\": \"verdant-meadow\"", "\"lookId\": \"Verdant Meadow\"", "World 'meadow': the look id 'Verdant Meadow' must be lower-case words joined by hyphens")]
    [InlineData(", \"lookId\": \"verdant-meadow\"", "", "World 'meadow': the look id '' must be lower-case words joined by hyphens")]
    [InlineData("\"stars\": [100, 200, 300] }", "\"stars\": [100, 200, 300], \"spawns\": [{ \"modifier\": \"golden\", \"chance\": 0.1, \"maximum\": 1 }] }", "World 'meadow' level 1: the spawn modifier 'golden' is unknown")]
    [InlineData("\"stars\": [100, 200, 300] }", "\"stars\": [100, 200, 300], \"spawns\": [{ \"modifier\": \"gold\", \"chance\": 1.5, \"maximum\": 1 }] }", "World 'meadow' level 1: the 'gold' spawn chance must be above 0 and at most 1, not 1.5")]
    [InlineData("\"stars\": [100, 200, 300] }", "\"stars\": [100, 200, 300], \"spawns\": [{ \"modifier\": \"gold\", \"chance\": 0.5, \"maximum\": 0 }] }", "World 'meadow' level 1: the 'gold' spawn needs a maximum of at least 1, not 0")]
    public void ABrokenWorldOrLevel_IsRefused_NamingWhereItIs(string valid, string broken, string expected)
    {
        string json = Catalog(ValidWorld.Replace(valid, broken, StringComparison.Ordinal), ValidEndless);
        json.Should().NotBe(Catalog(ValidWorld, ValidEndless), "the test breaks the catalog");

        Action load = () => ArcadeCatalog.Parse(json, ModifierCatalog.Default);

        load.Should().Throw<InvalidDataException>().Which.Message.Should().Contain(expected);
    }

    [Fact]
    public void ACatalogWithManyProblems_ListsEveryOneOfThem_AtOnce()
    {
        string worlds = """
            { "id": "meadow", "name": "", "lookId": "verdant-meadow", "order": 1, "color": "#3FAE5A", "starsToUnlock": 3, "levels": [
              { "number": 1, "board": "Tiny", "seconds": 5, "stars": [0, 1, 2], "minimumWords": -1 } ] },
            { "id": "meadow", "name": "Copy", "lookId": "verdant-meadow", "order": 3, "color": "#123456", "starsToUnlock": 1 }
            """;
        string json = Catalog(worlds, """{ "board": "Standard", "startSeconds": 0, "maximumSeconds": 90, "secondsForWords": [], "waveSeconds": 0, "drainPerWave": -1, "maximumDrain": 0.5 }""", schema: 2);

        Action load = () => ArcadeCatalog.Parse(json, ModifierCatalog.Default);

        string message = load.Should().Throw<InvalidDataException>().Which.Message;
        message.Should().ContainAll(
            "schema version 2; this build reads version 1",
            "World 'meadow' has no name",
            "World 'meadow' level 1: the board 'Tiny' is not an arcade board",
            "World 'meadow' level 1: the timer must be from 30 to 600 seconds, not 5",
            "World 'meadow' level 1: a level needs three star scores",
            "World 'meadow' level 1: the minimum word count can't be negative (-1)",
            "Two worlds have the id 'meadow'",
            "Two worlds have the look id 'verdant-meadow'",
            "the world order must run 1, 2, 3 and so on; it is number 3 where 2 belongs",
            "unlocks with 0 stars, not 3",
            "Endless: the clock must start above 0 seconds, not 0",
            "Endless: a wave must last above 0 seconds, not 0",
            "Endless: the drain per wave can't be negative and the fastest drain must be at least 1",
            "Endless: words must add time");
    }

    [Fact]
    public void ACatalogWithoutWorldsOrEndless_OrWithAnUnknownField_IsRefused()
    {
        Action noWorlds = () => ArcadeCatalog.Parse("""{ "schemaVersion": 1, "worlds": [] }""", ModifierCatalog.Default);
        Action misspelt = () => ArcadeCatalog.Parse("""{ "schemaVersion": 1, "wrolds": [] }""", ModifierCatalog.Default);
        Action notJson = () => ArcadeCatalog.Parse("not json", ModifierCatalog.Default);

        noWorlds.Should().Throw<InvalidDataException>().Which.Message.Should().ContainAll("has no worlds", "has no Endless rules");
        misspelt.Should().Throw<InvalidDataException>().Which.Message.Should().Contain("not valid JSON");
        notJson.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void AValidCatalog_Loads_WithItsWorldsInOrder()
    {
        string worlds = ValidWorld + """, { "id": "glacier", "name": "Glacier Peaks", "lookId": "glacier-peaks", "order": 2, "color": "#5EC8E8", "starsToUnlock": 2 }""";

        ArcadeCatalog catalog = ArcadeCatalog.Parse(Catalog(worlds, ValidEndless), ModifierCatalog.Default);

        catalog.Worlds.Select(world => world.Id).Should().Equal("meadow", "glacier");
        catalog.TryGetWorld("glacier", out ArcadeWorld? glacier).Should().BeTrue();
        glacier!.IsPlayable.Should().BeFalse();
        catalog.TryGetWorld("atlantis", out _).Should().BeFalse();
        FluentActions.Invoking(() => catalog.GetWorld("atlantis")).Should().Throw<KeyNotFoundException>();
    }

    internal static string Catalog(string worlds, string endless, int schema = 1, string? tuning = ValidTuning, string? economy = ValidEconomy, string? bosses = null)
    {
        string tuningPart = tuning is null ? string.Empty : $$""", "tuning": {{tuning}}""";
        string economyPart = economy is null ? string.Empty : $$""", "economy": {{economy}}""";
        string bossesPart = bosses is null ? string.Empty : $$""", "bosses": [{{bosses}}]""";
        return $$"""{ "schemaVersion": {{schema}}, "worlds": [{{worlds}}], "endless": {{endless}}{{tuningPart}}{{economyPart}}{{bossesPart}} }""";
    }
}
