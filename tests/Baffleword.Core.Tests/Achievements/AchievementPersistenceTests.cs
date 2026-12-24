// <copyright file="AchievementPersistenceTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Achievements;

using AwesomeAssertions;
using Baffleword.Core.Achievements;
using Baffleword.Core.Models;
using Baffleword.Core.Services;
using Moq;
using Xunit;

/// <summary>
/// Unlocks are saved with their keys, counters persist and drive tiered unlocks across sessions,
/// legacy rows migrate to keys, and loading is idempotent.
/// </summary>
public sealed class AchievementPersistenceTests
{
    [Fact]
    public async Task Unlock_IsSavedWithItsKeyAndTime()
    {
        var store = new FakeAchievementStore();
        AchievementService sut = AchievementTestData.Service(store);

        sut.CheckAchievements(AchievementTestData.Round("CAT"), new GameStatistics { TotalRoundsPlayed = 1 });
        await sut.FlushAsync();

        store.Row(1).Should().Be(new StoredAchievement(1, "core.first-words", true, AchievementTestData.Start.UtcDateTime));
        store.Row(19)!.Key.Should().Be("core.no-mistakes");
    }

    [Fact]
    public async Task StatisticCounters_MirrorTheLifetimeStatistics_InTheStore()
    {
        var store = new FakeAchievementStore();
        AchievementService sut = AchievementTestData.Service(store);

        sut.CheckAchievements(AchievementTestData.Round("CAT"), new GameStatistics { TotalRoundsPlayed = 37, TotalWordsFound = 420 });
        await sut.FlushAsync();

        store.Counter("core.rounds-played").Should().Be(37);
        store.Counter("core.words-found").Should().Be(420);
    }

    [Fact]
    public async Task TotalCounters_PersistAndDriveTieredUnlocks_AcrossSessions()
    {
        var store = new FakeAchievementStore();

        AchievementService first = AchievementTestData.Service(store, FeatureAvailability.All);
        first.RecordEvent("ice.layers-thawed", 20).Should().BeEmpty();
        await first.FlushAsync();
        store.Counter("ice.layers-thawed").Should().Be(20);

        AchievementService second = AchievementTestData.Service(store, FeatureAvailability.All);
        await second.LoadAsync();
        second.GetCounterValue("ice.layers-thawed").Should().Be(20);
        second.RecordEvent("ice.layers-thawed", 5).Select(a => a.Key).Should().Equal("ice.icebreaker.bronze");
        await second.FlushAsync();

        AchievementService third = AchievementTestData.Service(store, FeatureAvailability.All);
        await third.LoadAsync();
        third.RecordEvent("ice.layers-thawed", 75).Select(a => a.Key).Should().Equal(["ice.icebreaker.silver"], "bronze is already unlocked from the earlier session");
        await third.FlushAsync();

        store.Counter("ice.layers-thawed").Should().Be(100);
        Achievement gold = third.GetAllAchievements().Single(a => a.Key == "ice.icebreaker.gold");
        third.GetProgress(gold).Should().Be(new AchievementProgress(100, 500));
        store.Row(AchievementCatalog.Default.FindByKey("ice.icebreaker.bronze")!.Id)!.IsUnlocked.Should().BeTrue();
    }

    [Fact]
    public async Task BestCounters_KeepTheHighestValue_AcrossSessions()
    {
        var store = new FakeAchievementStore();
        AchievementService first = AchievementTestData.Service(store, FeatureAvailability.All);
        first.RecordBest("daily.best-streak", 5).Select(a => a.Key).Should().Equal("daily.streak.bronze");
        await first.FlushAsync();

        AchievementService second = AchievementTestData.Service(store, FeatureAvailability.All);
        await second.LoadAsync();
        second.RecordBest("daily.best-streak", 4).Should().BeEmpty();
        second.GetCounterValue("daily.best-streak").Should().Be(5);
        second.RecordBest("daily.best-streak", 30).Select(a => a.Key).Should().Equal("daily.streak.silver", "daily.streak.gold");
        await second.FlushAsync();

        store.Counter("daily.best-streak").Should().Be(30);
    }

    [Fact]
    public async Task LegacyRows_AreMigratedToKeys_KeepingUnlockStateAndDates()
    {
        var store = new FakeAchievementStore();
        var unlockedAt = new DateTime(2025, 3, 14, 15, 9, 26, DateTimeKind.Utc);
        foreach ((int id, string _, string _) in LegacyAchievementOracle.Definitions)
        {
            bool unlocked = id % 3 == 0;
            store.Seed(new StoredAchievement(id, Key: null, unlocked, unlocked ? unlockedAt.AddDays(id) : null));
        }

        AchievementService sut = AchievementTestData.Service(store);
        await sut.LoadAsync();

        IReadOnlyList<StoredAchievement> rows = store.Rows();
        rows.Should().HaveCount(26);
        foreach (StoredAchievement row in rows)
        {
            AchievementDefinition definition = AchievementCatalog.Default.FindById(row.Id)!;
            row.Key.Should().Be(definition.Key);
            row.IsUnlocked.Should().Be(row.Id % 3 == 0, definition.Key);
            row.UnlockedAt.Should().Be(row.IsUnlocked ? unlockedAt.AddDays(row.Id) : null, definition.Key);

            Achievement loaded = sut.GetAllAchievements().Single(a => a.Id == row.Id);
            loaded.IsUnlocked.Should().Be(row.IsUnlocked);
            loaded.UnlockedAt.Should().Be(row.UnlockedAt);
        }
    }

    [Fact]
    public async Task LoadAsync_IsIdempotent()
    {
        var store = new FakeAchievementStore();
        store.Seed(new StoredAchievement(4, null, true, AchievementTestData.Start.UtcDateTime));
        AchievementService sut = AchievementTestData.Service(store);

        await sut.LoadAsync();
        IReadOnlyList<string> afterFirst = store.Writes;
        await sut.LoadAsync();

        afterFirst.Should().Equal("save core.centurion");
        store.Writes.Should().Equal(afterFirst, "a second load finds every row already keyed");
        sut.GetAllAchievements().Count(a => a.IsUnlocked).Should().Be(1);
    }

    [Fact]
    public void LoadState_IsIdempotent_NeverRelocks_AndKeepsTheEarliestDate()
    {
        AchievementService sut = AchievementTestData.Service();
        var early = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var late = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        List<Achievement> saved =
        [
            new() { Id = 2, IsUnlocked = true, UnlockedAt = late },
            new() { Key = "core.linguist", IsUnlocked = true, UnlockedAt = early },
        ];

        sut.LoadState(saved);
        sut.LoadState(saved);
        sut.LoadState([new Achievement { Id = 2, IsUnlocked = true, UnlockedAt = early }, new Achievement { Id = 3, IsUnlocked = false }]);

        Achievement hoarder = sut.GetAllAchievements().Single(a => a.Id == 2);
        Achievement linguist = sut.GetAllAchievements().Single(a => a.Id == 3);
        hoarder.UnlockedAt.Should().Be(early, "the earlier unlock date wins");
        linguist.IsUnlocked.Should().BeTrue("a stale locked row never re-locks an unlock");
        sut.GetAllAchievements().Count(a => a.IsUnlocked).Should().Be(2);
    }

    [Fact]
    public async Task LoadAsync_SeedsStatisticCountersFromTheLifetimeStatistics()
    {
        var store = new FakeAchievementStore();
        var statistics = new Mock<IStatisticsService>();
        statistics.Setup(s => s.GetStatisticsAsync()).ReturnsAsync(new GameStatistics { TotalRoundsPlayed = 37, TotalWordsFound = 812 });
        AchievementService sut = AchievementTestData.Service(store, statistics: statistics.Object);

        await sut.LoadAsync();

        Achievement veteran = sut.GetAllAchievements().Single(a => a.Key == "core.veteran");
        sut.GetProgress(veteran).Should().Be(new AchievementProgress(37, 50));
        store.Counter("core.rounds-played").Should().Be(37);
        store.Counter("core.words-found").Should().Be(812);
        veteran.IsUnlocked.Should().BeFalse();
    }

    [Fact]
    public async Task UnknownStoredRowsAndCounters_AreIgnored()
    {
        var store = new FakeAchievementStore();
        store.Seed(new StoredAchievement(9000, "gone.removed", true, null));
        store.SeedCounter("gone.counter", 12);
        AchievementService sut = AchievementTestData.Service(store);

        await sut.LoadAsync();

        sut.GetAllAchievements().Should().NotContain(a => a.IsUnlocked);
        sut.GetCounterValue("gone.counter").Should().Be(0);
    }

    [Fact]
    public async Task AFailingStore_IsLogged_AndPlayCarriesOn()
    {
        var store = new FakeAchievementStore { FailWrites = true };
        AchievementService sut = AchievementTestData.Service(store);

        IReadOnlyList<Achievement> unlocked = sut.CheckAchievements(AchievementTestData.Round("CAT"), new GameStatistics { TotalRoundsPlayed = 1 });
        await sut.FlushAsync();

        unlocked.Should().Contain(a => a.Key == "core.first-words");
        store.Rows().Should().BeEmpty();
    }
}
