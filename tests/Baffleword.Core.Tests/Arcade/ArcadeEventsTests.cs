// <copyright file="ArcadeEventsTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Achievements;
using Baffleword.Core.Arcade;
using Baffleword.Core.Models;
using Baffleword.Core.Random;
using Baffleword.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// Arcade play emits the achievement counter events the Arcade achievements need, and the data-driven
/// achievement system consumes them: with the Arcade and Endless features available they unlock the catalog's
/// achievements (Arcade Debut, Climber, Combo King, Fever Pitch, Rare Collector, Survivor, Score Attack, Meadow Master),
/// and with the features M6 ships they unlock nothing and list nothing. The tiles' and hazards'
/// events (ice, vines, bombs, lightning, the flood, the wind, Ash) count and unlock their achievements. Coins
/// earned and spent, and the bank filled to every cap, reach the achievement counters.
/// </summary>
public sealed class ArcadeEventsTests
{
    private static readonly BoardSeed _seed = new(7);

    [Fact]
    public void CoinsEarnedAndSpent_AndABankFilledToEveryCap_AreCounted_TheFillOnce()
    {
        ArcadeEconomy economy = ArcadeEconomy.Shipped;
        var bank = new ConsumableBank(economy.StackCap, economy.Consumables.Select(item => KeyValuePair.Create(item.Id, economy.StackCap)).Skip(1));
        bool before = ArcadeEvents.IsBankFull(economy, bank);
        bank.TryAdd(economy.Consumables[0].Id);
        for (int i = 1; i < economy.StackCap; i++)
        {
            bank.TryAdd(economy.Consumables[0].Id);
        }

        ArcadeEvents.ForCoinsEarned(180).Should().Equal(new ArcadeCounterEvent(ArcadeEvents.CoinsEarned, CounterKind.Total, 180));
        ArcadeEvents.ForCoinsEarned(0).Should().BeEmpty();
        before.Should().BeFalse("one stack was empty");
        ArcadeEvents.IsBankFull(economy, bank).Should().BeTrue();
        ArcadeEvents.ForBank(spent: 35, wasFull: false, isFull: true).Should().Equal(
            new ArcadeCounterEvent(ArcadeEvents.CoinsSpent, CounterKind.Total, 35),
            new ArcadeCounterEvent(ArcadeEvents.BankFilled, CounterKind.Total, 1));
        ArcadeEvents.ForBank(spent: 0, wasFull: true, isFull: true).Should().BeEmpty("a bank already full counts once, when it filled");
        AchievementCatalog.Default.Counters.Select(counter => counter.Id).Should().Contain([ArcadeEvents.CoinsEarned, ArcadeEvents.CoinsSpent, ArcadeEvents.BankFilled], "the catalog keeps the counters");
    }

    [Fact]
    public void AClearedLevel_CountsAsCleared_AndOffersItsLevelAndComboAsBests()
    {
        var cleared = new ArcadeLevelResult { WorldId = "meadow", Level = 4, Score = 2000, Stars = 2, BestComboHundredths = 275 };

        ArcadeEvents.ForLevel(cleared, 4).Should().Equal(
            new ArcadeCounterEvent("arcade.levels-cleared", CounterKind.Total, 1),
            new ArcadeCounterEvent("arcade.highest-level", CounterKind.Best, 4),
            new ArcadeCounterEvent("combo.best-multiplier-tenths", CounterKind.Best, 27));
        ArcadeEvents.ForLevel(cleared with { Stars = 0 }, 4).Should().NotContain(e => e.CounterId == ArcadeEvents.LevelsCleared, "a failed level is not cleared");
    }

    [Theory]
    [InlineData(4, "AEJQXZ", false, true)]
    [InlineData(5, "AEJQXZ", true, true)]
    [InlineData(9, "AEJQX", true, false)]
    public void ARun_CountsFeverPitchAndRareCollector_ByItsFeversAndLetters(int fevers, string letters, bool feverPitch, bool rareLetters)
    {
        ArcadeRunRecord run = Run(ArcadeMode.LevelRun) with { Fevers = fevers, LettersUsed = letters };

        IReadOnlyList<ArcadeCounterEvent> events = ArcadeEvents.ForRun(run);

        events.Any(e => e.CounterId == ArcadeEvents.FeverPitchRuns).Should().Be(feverPitch);
        events.Any(e => e.CounterId == ArcadeEvents.RareLetterRuns).Should().Be(rareLetters);
        events.Should().NotContain(e => e.CounterId.StartsWith("endless.", StringComparison.Ordinal), "a Level Run is not Endless");
    }

    [Fact]
    public void AnEndlessRun_OffersItsScoreWholeMinutesAndComboAsBests()
    {
        ArcadeRunRecord run = Run(ArcadeMode.Endless) with { Score = 123_456, PlayTime = TimeSpan.FromSeconds(299.9), BestComboHundredths = 300 };

        ArcadeEvents.ForRun(run).Should().Equal(
            new ArcadeCounterEvent("endless.best-score", CounterKind.Best, 123_456),
            new ArcadeCounterEvent("endless.best-survival-minutes", CounterKind.Best, 4),
            new ArcadeCounterEvent("combo.best-multiplier-tenths", CounterKind.Best, 30));
    }

    [Fact]
    public void AWorld_IsMasteredOnce_WhenEveryLevelHasThreeStars()
    {
        IReadOnlyList<ArcadeWorld> worlds = ArcadeCatalog.Default.Worlds;
        WorldProgress ten = ArcadeProgressService.Measure(worlds, Meadow(10));
        WorldProgress eleven = ArcadeProgressService.Measure(worlds, Meadow(11));

        ArcadeEvents.ForProgress(ten, eleven).Should().Equal(
            new ArcadeCounterEvent("meadow.mastered", CounterKind.Total, 1),
            new ArcadeCounterEvent("cosmetics.unlocked", CounterKind.Best, 3));
        ArcadeEvents.ForProgress(eleven, eleven).Should().BeEmpty("the meadow was mastered already");
        ArcadeEvents.ForProgress(ten, ten).Should().BeEmpty("the boss level counts toward mastery: ten levels at three stars aren't enough");
        ArcadeEvents.ForProgress(WorldProgress.AllReached(worlds), WorldProgress.AllReached(worlds)).Should().BeEmpty("worlds without levels are never mastered");
    }

    [Fact]
    public void WithTheArcadeAvailable_TheEvents_UnlockTheCatalogsArcadeAchievements()
    {
        var achievements = new AchievementService(NullLogger<AchievementService>.Instance, features: FeatureAvailability.All);

        IReadOnlyList<Achievement> unlocked = ArcadeEvents.Report(achievements, EveryKindOfEvent());

        unlocked.Select(achievement => achievement.Key).Should().BeEquivalentTo(
            "arcade.debut",
            "arcade.climber.bronze",
            "combo.multiplier.bronze",
            "combo.multiplier.silver",
            "combo.multiplier.gold",
            "fever.pitch",
            "score.rare-letters",
            "endless.survivor.bronze",
            "endless.high-score.bronze",
            "meadow.mastery");
        achievements.GetCounterValue(ArcadeEvents.HighestLevel).Should().Be(10);
    }

    [Fact]
    public void SavedLevelAndRunEvents_AwardThePlayableArcadeAchievements()
    {
        var achievements = new AchievementService(NullLogger<AchievementService>.Instance);

        IReadOnlyList<Achievement> unlocked = ArcadeEvents.Report(achievements, EveryKindOfEvent());

        unlocked.Select(achievement => achievement.Key).Should().Contain(["arcade.debut", "meadow.mastery", "fever.pitch"]);
        achievements.GetAllAchievements().Should().Contain(achievement => achievement.Key == "arcade.climber.gold");
    }

    [Fact]
    public void EveryCounterTheArcadeFeeds_IsInTheAchievementCatalog_WithItsKind()
    {
        foreach (ArcadeCounterEvent counted in EveryKindOfEvent())
        {
            AchievementCatalog.Default.FindCounter(counted.CounterId).Should().NotBeNull(counted.CounterId)
                .And.Match<AchievementCounterDefinition>(counter => counter.Kind == counted.Kind);
        }
    }

    [Fact]
    public void TheTilesEffects_CountThawedLayers_Avalanches_AndVinesCut()
    {
        TilePosition[] squares = [.. Enumerable.Range(0, 6).Select(column => new TilePosition(column / 4, column % 4))];
        AppliedModifierEffect[] effects =
        [
            Neighbour(FrozenModifier.ModifierId, new SetModifierStateEffect(squares[0], new ModifierState(1, TimeSpan.Zero))),
            .. squares.Skip(1).Take(5).Select(square => Neighbour(FrozenModifier.ModifierId, new ClearModifierEffect(square))),
            Neighbour(VineModifier.ModifierId, new ClearModifierEffect(new TilePosition(3, 3))),
            Neighbour(VineModifier.ModifierId, new ClearModifierEffect(new TilePosition(3, 2)), applied: false),
            new(new TilePosition(2, 2), ClockModifier.ModifierId, ModifierTrigger.Used, new TimeChangeEffect(TimeSpan.FromSeconds(5)), Applied: true),
        ];

        ArcadeEvents.ForEffects(effects).Should().Equal(
            new ArcadeCounterEvent(ArcadeEvents.IceLayersThawed, CounterKind.Total, 6),
            new ArcadeCounterEvent(ArcadeEvents.IceAvalanches, CounterKind.Total, 1),
            new ArcadeCounterEvent(ArcadeEvents.VinesCut, CounterKind.Total, 1));
        ArcadeEvents.ForEffects(effects.Skip(2)).Should().NotContain(
            counted => counted.CounterId == ArcadeEvents.IceAvalanches, "four tiles freed by one word are not an avalanche");
    }

    [Fact]
    public void TorchAndShears_CountTheLayersMelted_AndTheVinesCut()
    {
        ArcadeEconomy economy = ArcadeCatalog.Default.Economy;
        ConsumableDefinition torch = economy.Consumables.Single(item => item.Kind == ConsumableKind.MeltIce);
        ConsumableDefinition shears = economy.Consumables.Single(item => item.Kind == ConsumableKind.CutVines);
        var melted = new ClearedTiles([new TilePosition(0, 0), new TilePosition(0, 1)], 5);
        var cut = new ClearedTiles([new TilePosition(1, 0), new TilePosition(1, 1), new TilePosition(1, 2)], 0);

        ArcadeEvents.ForConsumable(new ConsumableUse { Consumable = torch, Status = ConsumableUseStatus.Used, Cleared = melted })
            .Should().Equal(new ArcadeCounterEvent(ArcadeEvents.IceLayersThawed, CounterKind.Total, 5));
        ArcadeEvents.ForConsumable(new ConsumableUse { Consumable = shears, Status = ConsumableUseStatus.Used, Cleared = cut })
            .Should().Equal(new ArcadeCounterEvent(ArcadeEvents.VinesCut, CounterKind.Total, 3));
        ArcadeEvents.ForConsumable(new ConsumableUse { Consumable = torch, Status = ConsumableUseStatus.NothingToClear }).Should().BeEmpty();
    }

    [Theory]
    [InlineData(3, 0.625, true)]
    [InlineData(3, 0.5625, false)]
    [InlineData(0, 0.75, false)]
    public void ALevelClearedWhileOvergrown_CountsForJungleEscape(int stars, double overgrown, bool counts)
    {
        var result = new ArcadeLevelResult { WorldId = "meadow", Level = 5, Score = 4200, Stars = stars, OvergrownShare = overgrown };

        ArcadeEvents.ForLevel(result, 5).Any(counted => counted.CounterId == ArcadeEvents.OvergrownClears).Should().Be(counts);
    }

    [Fact]
    public void WithTheArcadeAvailable_TheTilesEvents_UnlockIcebreakerAvalancheAndGardener()
    {
        var achievements = new AchievementService(NullLogger<AchievementService>.Instance, features: FeatureAvailability.All);
        ArcadeCounterEvent[] events =
        [
            new(ArcadeEvents.IceLayersThawed, CounterKind.Total, 25),
            new(ArcadeEvents.IceAvalanches, CounterKind.Total, 1),
            new(ArcadeEvents.VinesCut, CounterKind.Total, 25),
            new(ArcadeEvents.OvergrownClears, CounterKind.Total, 1),
        ];

        IReadOnlyList<Achievement> unlocked = ArcadeEvents.Report(achievements, events);

        unlocked.Select(achievement => achievement.Key).Should().BeEquivalentTo(
            "ice.icebreaker.bronze", "ice.avalanche", "vines.gardener.bronze", "vines.escape");
    }

    [Fact]
    public void TheHazardsEffects_CountDefusesCloseCallsChainReactionsLightningChainsAndTopRowDrains()
    {
        TilePosition at = new(0, 0);
        AppliedModifierEffect[] effects =
        [
            Used(BombModifier.ModifierId, new BombDefusedEffect(at, CloseCall: true)),
            Used(BombModifier.ModifierId, new BombDefusedEffect(new TilePosition(0, 1), CloseCall: false)),
            Ticked(BombModifier.ModifierId, new BombExplodedEffect(at, 1)),
            Ticked(BombModifier.ModifierId, new BombExplodedEffect(at, 2)),
            Ticked(BombModifier.ModifierId, new BombExplodedEffect(at, 3)),
            Ticked(BombModifier.ModifierId, new BombExplodedEffect(at, 4)),
            Used(LightningModifier.ModifierId, new LightningChainEffect(at, 1)),
            Used(LightningModifier.ModifierId, new LightningChainEffect(at, 4)),
            Used(LightningModifier.ModifierId, new LightningChainEffect(at, 5)),
            new(at, WeatherKinds.SourceOf(WeatherKind.Flood), ModifierTrigger.Weather, new WaterChangedEffect(3, 2, 3), Applied: true),
            new(at, WeatherKinds.SourceOf(WeatherKind.Flood), ModifierTrigger.Weather, new WaterChangedEffect(2, 1, 3), Applied: true),
            Used(BombModifier.ModifierId, new BombDefusedEffect(at, CloseCall: true)) with { Applied = false },
        ];

        ArcadeEvents.ForEffects(effects).Should().Equal(
            new ArcadeCounterEvent(ArcadeEvents.BombsDefused, CounterKind.Total, 2),
            new ArcadeCounterEvent(ArcadeEvents.BombCloseCalls, CounterKind.Total, 1),
            new ArcadeCounterEvent(ArcadeEvents.ChainReactions, CounterKind.Total, 1),
            new ArcadeCounterEvent(ArcadeEvents.LightningChains, CounterKind.Total, 2),
            new ArcadeCounterEvent(ArcadeEvents.LongChains, CounterKind.Total, 1),
            new ArcadeCounterEvent(ArcadeEvents.TopRowDrains, CounterKind.Total, 1));
        new WaterChangedEffect(3, 2, 3).DrainedFromTheHighest.Should().BeTrue();
        new WaterChangedEffect(2, 3, 3).DrainedFromTheHighest.Should().BeFalse("a rise drains nothing");
        new WaterChangedEffect(2, 1, 3).DrainedFromTheHighest.Should().BeFalse();
    }

    [Theory]
    [InlineData(3, true, 6, true, true)]
    [InlineData(3, false, 5, false, false)]
    [InlineData(0, true, 9, false, false)]
    public void ALevelClearedAtTheFloodsHighest_OrWith6Ash_CountsForDeepDiverAndLavaHopper(int stars, bool floodAtItsHighest, int ash, bool deep, bool ashClear)
    {
        var result = new ArcadeLevelResult { WorldId = "storm", Level = 9, Score = 8000, Stars = stars, FloodAtItsHighest = floodAtItsHighest, AshTiles = ash };

        IReadOnlyList<ArcadeCounterEvent> events = ArcadeEvents.ForLevel(result, 39);

        events.Any(counted => counted.CounterId == ArcadeEvents.DeepClears).Should().Be(deep);
        events.Any(counted => counted.CounterId == ArcadeEvents.AshClears).Should().Be(ashClear);
    }

    [Fact]
    public void WithTheArcadeAvailable_TheHazardsEvents_UnlockTheirAchievements()
    {
        var achievements = new AchievementService(NullLogger<AchievementService>.Instance, features: FeatureAvailability.All);
        ArcadeCounterEvent[] events =
        [
            new(ArcadeEvents.BombsDefused, CounterKind.Total, 10),
            new(ArcadeEvents.BombCloseCalls, CounterKind.Total, 1),
            new(ArcadeEvents.ChainReactions, CounterKind.Total, 1),
            new(ArcadeEvents.NineExplosionRuns, CounterKind.Total, 1),
            new(ArcadeEvents.LightningChains, CounterKind.Total, 25),
            new(ArcadeEvents.LongChains, CounterKind.Total, 1),
            new(ArcadeEvents.TopRowDrains, CounterKind.Total, 1),
            new(ArcadeEvents.DeepClears, CounterKind.Total, 1),
            new(ArcadeEvents.FlippedTileWords, CounterKind.Total, 1),
            new(ArcadeEvents.AshClears, CounterKind.Total, 1),
        ];

        IReadOnlyList<Achievement> unlocked = ArcadeEvents.Report(achievements, events);

        string[] expected =
        [
            "bombs.squad.bronze", "bombs.close-call", "bombs.chain", "secret.nine-lives", "lightning.conductor.bronze", "lightning.chaser",
            "water.high-dry", "water.deep-diver", "wind.gone", "lava.firewalker",
        ];
        unlocked.Select(achievement => achievement.Key).Should().BeEquivalentTo(expected);
        events.Should().AllSatisfy(counted => AchievementCatalog.Default.FindCounter(counted.CounterId).Should().NotBeNull(counted.CounterId)
            .And.Match<AchievementCounterDefinition>(counter => counter.Kind == counted.Kind));
    }

    private static AppliedModifierEffect Used(string modifier, ModifierEffect effect) =>
        new(new TilePosition(0, 0), modifier, ModifierTrigger.Used, effect, Applied: true);

    private static AppliedModifierEffect Ticked(string modifier, ModifierEffect effect) =>
        new(new TilePosition(0, 0), modifier, ModifierTrigger.Tick, effect, Applied: true);

    private static AppliedModifierEffect Neighbour(string modifier, ModifierEffect effect, bool applied = true) =>
        new(effect.Square ?? new TilePosition(0, 0), modifier, ModifierTrigger.NeighborUsed, effect, applied);

    // One event of every kind the Arcade makes: a cleared level 10 at ×3.0, a run with five Fevers and J, Q, X and Z,
    // an Endless run of three minutes and 100,000 points, and the meadow mastered.
    private static List<ArcadeCounterEvent> EveryKindOfEvent()
    {
        IReadOnlyList<ArcadeWorld> worlds = ArcadeCatalog.Default.Worlds;
        return
        [
            .. ArcadeEvents.ForLevel(new ArcadeLevelResult { WorldId = "meadow", Level = 10, Score = 6200, Stars = 3, BestComboHundredths = 300 }, 10),
            .. ArcadeEvents.ForRun(Run(ArcadeMode.LevelRun) with { Fevers = 5, LettersUsed = "AJQSXZ" }),
            .. ArcadeEvents.ForRun(Run(ArcadeMode.Endless) with { Score = 100_000, PlayTime = TimeSpan.FromMinutes(3) }),
            .. ArcadeEvents.ForProgress(ArcadeProgressService.Measure(worlds, Meadow(10)), ArcadeProgressService.Measure(worlds, Meadow(11))),
        ];
    }

    private static ArcadeRunRecord Run(ArcadeMode mode) => new()
    {
        Mode = mode,
        WorldId = mode == ArcadeMode.LevelRun ? "meadow" : null,
        Seed = _seed,
        Outcome = mode == ArcadeMode.LevelRun ? ArcadeRunOutcome.Failed : ArcadeRunOutcome.TimeUp,
        Score = 1000,
        StartedAtUtc = DateTime.UnixEpoch,
        FinishedAtUtc = DateTime.UnixEpoch,
    };

    // The meadow's first levels, each at three stars.
    private static ArcadeLevelRecord[] Meadow(int levels) =>
        [.. Enumerable.Range(1, levels).Select(level => new ArcadeLevelRecord("meadow", level, 3, 9000, 1, 1, DateTime.UnixEpoch))];
}
