// <copyright file="AchievementFeatureGateTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Achievements;

using AwesomeAssertions;
using Baffleword.Core.Achievements;
using Baffleword.Core.Models;
using Baffleword.Core.Services;
using Xunit;

/// <summary>
/// Achievements for a feature that has not shipped never unlock, never count progress and are not listed.
/// </summary>
public sealed class AchievementFeatureGateTests
{
    [Fact]
    public void GetAllAchievements_ListsOnlyAchievementsForShippedFeatures()
    {
        AchievementService sut = AchievementTestData.Service();

        sut.GetAllAchievements().Should().HaveCount(213)
            .And.OnlyContain(a => FeatureAvailability.ShippedFeatures.Contains(a.Definition!.RequiredFeature));
        AchievementTestData.Service(features: FeatureAvailability.All).GetAllAchievements().Should().HaveCount(213);
    }

    [Fact]
    public void UnavailableFeature_NeverUnlocks_FromEventsOrBestValues()
    {
        var store = new FakeAchievementStore();
        AchievementService sut = AchievementTestData.Service(store, features: new FeatureAvailability([AchievementFeature.Tournament]));

        IReadOnlyList<Achievement> fromEvents = sut.RecordEvent("spells.counters", 5000);
        IReadOnlyList<Achievement> fromBest = sut.RecordBest("spells.discovered", 365);

        fromEvents.Should().BeEmpty();
        fromBest.Should().BeEmpty();
        sut.GetCounterValue("spells.counters").Should().Be(0, "an unshipped feature's counter does not move");
        sut.GetCounterValue("spells.discovered").Should().Be(0);
    }

    [Fact]
    public async Task UnavailableFeature_NeverUnlocks_FromRounds_EvenWithAStoredCounterPastItsTarget()
    {
        var store = new FakeAchievementStore();
        store.SeedCounter("spells.counters", 9999);
        AchievementService sut = AchievementTestData.Service(store, features: new FeatureAvailability([AchievementFeature.Tournament]));
        await sut.LoadAsync();

        IReadOnlyList<Achievement> unlocked = sut.CheckAchievements(AchievementTestData.Round("CAT"), new GameStatistics { TotalRoundsPlayed = 200, TotalWordsFound = 5000 });

        unlocked.Should().NotBeEmpty("classic achievements still unlock");
        unlocked.Where(a => !a.Definition!.IsAvailable(FeatureAvailability.Shipped)).Select(a => a.Key)
            .Should().BeEmpty("future content stays hidden");
    }

    [Fact]
    public async Task StoredUnlocksForUnavailableFeatures_StayHidden()
    {
        var store = new FakeAchievementStore();
        AchievementDefinition spell = AchievementCatalog.Default.FindByKey("spells.counter")!;
        store.Seed(new StoredAchievement(spell.Id, spell.Key, true, AchievementTestData.Start.UtcDateTime));
        AchievementService sut = AchievementTestData.Service(store, features: new FeatureAvailability([AchievementFeature.Tournament]));

        await sut.LoadAsync();

        sut.GetAllAchievements().Should().NotContain(a => a.Key == spell.Key);
    }

    [Fact]
    public void AShippedFeature_ListsAndUnlocksItsAchievements()
    {
        var features = new FeatureAvailability([AchievementFeature.Tournament, AchievementFeature.Daily]);
        AchievementService sut = AchievementTestData.Service(features: features);

        IReadOnlyList<Achievement> unlocked = sut.RecordBest("daily.best-streak", 7);

        unlocked.Select(a => a.Key).Should().Equal("daily.streak.bronze", "daily.streak.silver");
        sut.GetAllAchievements().Should().Contain(a => a.Key == "secret.night-owl", "Daily secrets ship with Daily");
        sut.RecordEvent("spells.counters", 5000).Should().BeEmpty("Arcade is still unavailable");
    }

    [Fact]
    public void ShippedArcadeUnlocksStopAtPlayableContent()
    {
        AchievementService service = AchievementTestData.Service();
        service.RecordBest("arcade.highest-level", 100).Select(a => a.Key)
            .Should().Equal("arcade.climber.bronze", "arcade.climber.silver", "arcade.climber.gold", "arcade.climber.platinum");
        service.RecordEvent("meadow.boss-defeats").Select(a => a.Key).Should().Equal("meadow.boss");
        service.RecordEvent("atlantis.boss-defeats").Select(a => a.Key).Should().Equal("atlantis.boss");
        service.GetCounterValue("atlantis.boss-defeats").Should().Be(1);
    }

    [Fact]
    public void RecordEvent_RejectsUnknownCountersAndTheWrongKind()
    {
        AchievementService sut = AchievementTestData.Service(features: FeatureAvailability.All);

        FluentActions.Invoking(() => sut.RecordEvent("no.such-counter")).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => sut.RecordEvent("daily.best-streak")).Should().Throw<ArgumentException>().WithMessage("*Best counter*");
        FluentActions.Invoking(() => sut.RecordBest("spells.counters", 5)).Should().Throw<ArgumentException>().WithMessage("*Total counter*");
        FluentActions.Invoking(() => sut.RecordEvent("spells.counters", -1)).Should().Throw<ArgumentOutOfRangeException>();
    }
}
