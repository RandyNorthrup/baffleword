// <copyright file="ArcadeProgressServiceTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Tests.Arcade;

using AwesomeAssertions;
using Baffleword.Core.Achievements;
using Baffleword.Core.Arcade;
using Baffleword.Core.Random;
using Moq;
using Xunit;

/// <summary>
/// World progress. Worlds unlock with the total stars earned anywhere in the Level Run: a world is reached
/// once that total meets its threshold (the first from the start). Saving a level raises the change the title screen
/// listens for, and returns the progress after it with the achievement counter events it made, a world mastered among
/// them.
/// </summary>
public sealed class ArcadeProgressServiceTests
{
    private static readonly IReadOnlyList<ArcadeWorld> _worlds = ArcadeCatalog.Default.Worlds;

    [Fact]
    public void ANewPlayer_HasReachedOnlyTheFirstWorld()
    {
        WorldProgress progress = ArcadeProgressService.Measure(_worlds, []);

        Reached(progress).Should().Equal("meadow");
        progress.TotalStars.Should().Be(0);
        progress.Find("meadow")!.IsPlayable.Should().BeTrue();
        progress.Find("glacier")!.IsReached.Should().BeFalse();
        progress.IsReached("atlantis").Should().BeFalse();
        progress.Find("atlantis")!.IsReached.Should().BeFalse();
        progress.Find("missing").Should().BeNull();
    }

    [Theory]
    [InlineData(17, new[] { "meadow" })]
    [InlineData(18, new[] { "meadow", "glacier" })]
    [InlineData(30, new[] { "meadow", "glacier" })]
    public void AWorld_IsReachedOnceTheTotalStarsMeetItsThreshold(int stars, string[] reached)
    {
        WorldProgress progress = ArcadeProgressService.Measure(_worlds, MeadowRecords(stars));

        progress.TotalStars.Should().Be(stars);
        Reached(progress).Should().Equal(reached);
        progress.Find("glacier")!.World.IsPlayable.Should().BeTrue("Glacier Peaks has its levels from M7");
        progress.Find("caldera")!.World.IsPlayable.Should().BeTrue("Ember Caldera has its levels from M7");
        progress.Find("sands")!.IsPlayable.Should().BeFalse("the world requires 72 total stars");
    }

    [Fact]
    public void Stars_AreCountedPerWorld_AndRecordsOfLevelsTheCatalogLacksAreLeftOut()
    {
        ArcadeLevelRecord[] records =
        [
            new("meadow", 1, 3, 2600, 2, 1, DateTime.UnixEpoch),
            new("meadow", 2, 0, 900, 1, 0, null),
            new("meadow", 12, 3, 9999, 1, 1, DateTime.UnixEpoch),
            new("sands", 1, 3, 3000, 1, 1, DateTime.UnixEpoch),
            new("atlantis", 1, 3, 3000, 1, 1, DateTime.UnixEpoch),
            new("meadow", 3, 7, 5000, 1, 1, DateTime.UnixEpoch),
        ];

        WorldProgress progress = ArcadeProgressService.Measure(_worlds, records);

        progress.Find("meadow")!.Stars.Should().Be(3 + 0 + 3, "level 12 is not in the catalog (the boss level is its eleventh), and stars are at most 3");
        progress.Find("meadow")!.LevelsCleared.Should().Be(2);
        progress.Find("sands")!.Stars.Should().Be(3, "Shifting Sands has playable levels");
        progress.TotalStars.Should().Be(12);
    }

    [Fact]
    public void EveryWorldCanBeShownAsReached_ForPreviews()
    {
        WorldProgress all = WorldProgress.AllReached(_worlds);

        Reached(all).Should().HaveCount(12);
        all.TotalStars.Should().Be(0);
    }

    [Fact]
    public async Task SavingALevel_GoesToTheRepository_RaisesProgressChanged_AndReturnsItsEvents()
    {
        var repository = new Mock<IArcadeProgressRepository>();
        var record = new ArcadeLevelRecord("meadow", 1, 2, 1900, 1, 1, DateTime.UnixEpoch);
        DateTime saved = default;
        repository.Setup(r => r.GetLevelsAsync()).ReturnsAsync([]);
        repository.Setup(r => r.RecordLevelAsync(It.IsAny<ArcadeLevelResult>(), It.IsAny<DateTime>()))
            .Callback((ArcadeLevelResult _, DateTime at) => saved = at)
            .ReturnsAsync(record);
        var clock = new ManualTimeProvider();
        var service = new ArcadeProgressService(ArcadeCatalog.Default, repository.Object, clock);
        int changes = 0;
        service.ProgressChanged += (_, _) => changes++;
        var level = new ArcadeLevelResult { WorldId = "meadow", Level = 1, Score = 1900, Stars = 2, BestComboHundredths = 175 };

        ArcadeLevelSaved result = await service.RecordLevelAsync(level);

        result.Record.Should().BeSameAs(record);
        result.Events.Should().Equal(ArcadeEvents.ForLevel(level, 1));
        changes.Should().Be(1);
        saved.Should().Be(clock.GetUtcNow().UtcDateTime);
    }

    [Fact]
    public async Task TheLevelThatMastersAWorld_ReportsItsMastery_Once()
    {
        List<ArcadeLevelRecord> saved = [.. Enumerable.Range(1, 10).Select(level => new ArcadeLevelRecord("meadow", level, 3, 9000, 1, 1, DateTime.UnixEpoch))];
        var repository = new Mock<IArcadeProgressRepository>();
        repository.Setup(r => r.GetLevelsAsync()).ReturnsAsync(() => [.. saved]);
        repository.Setup(r => r.RecordLevelAsync(It.IsAny<ArcadeLevelResult>(), It.IsAny<DateTime>()))
            .ReturnsAsync((ArcadeLevelResult result, DateTime _) =>
            {
                var record = new ArcadeLevelRecord(result.WorldId, result.Level, result.Stars, result.Score, 1, 1, DateTime.UnixEpoch);
                saved.RemoveAll(row => row.Level == result.Level);
                saved.Add(record);
                return record;
            });
        var service = new ArcadeProgressService(ArcadeCatalog.Default, repository.Object);

        // The boss level counts toward mastery: its three stars, after the ten levels', master the meadow.
        var boss = new ArcadeLevelResult { WorldId = "meadow", Level = 11, Score = 7000, Stars = 3 };

        ArcadeLevelSaved first = await service.RecordLevelAsync(boss);
        ArcadeLevelSaved again = await service.RecordLevelAsync(boss);

        first.Events.Should().ContainSingle(e => e.CounterId == "meadow.mastered").Which.Should().Be(new ArcadeCounterEvent("meadow.mastered", CounterKind.Total, 1));
        first.Events.Should().Contain(new ArcadeCounterEvent(ArcadeEvents.HighestLevel, CounterKind.Best, 11));
        first.Progress.Find("meadow")!.Stars.Should().Be(33);
        first.Progress.IsReached("glacier").Should().BeTrue("33 stars pass glacier's 18");
        again.Events.Should().NotContain(e => e.CounterId == "meadow.mastered", "the meadow was mastered already");
    }

    [Fact]
    public async Task ALevelTheCatalogLacks_IsRefused_BeforeAnythingIsSaved()
    {
        var repository = new Mock<IArcadeProgressRepository>(MockBehavior.Strict);
        var service = new ArcadeProgressService(ArcadeCatalog.Default, repository.Object);

        await FluentActions.Awaiting(() => service.RecordLevelAsync(new ArcadeLevelResult { WorldId = "meadow", Level = 12, Score = 1, Stars = 1 }))
            .Should().ThrowAsync<ArgumentOutOfRangeException>();
        await FluentActions.Awaiting(() => service.RecordLevelAsync(new ArcadeLevelResult { WorldId = "missing", Level = 1, Score = 1, Stars = 1 }))
            .Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task WorldProgress_AndAWorldsLevels_AreReadFromTheRepository()
    {
        var repository = new Mock<IArcadeProgressRepository>();
        repository.Setup(r => r.GetLevelsAsync()).ReturnsAsync(
        [
            new ArcadeLevelRecord("meadow", 2, 1, 1300, 1, 1, null),
            new ArcadeLevelRecord("meadow", 1, 3, 2700, 3, 2, null),
            new ArcadeLevelRecord("sands", 1, 3, 2700, 3, 2, null),
        ]);
        var run = new ArcadeRunRecord { Mode = ArcadeMode.Endless, Seed = new BoardSeed(1), Outcome = ArcadeRunOutcome.TimeUp, Score = 10, StartedAtUtc = DateTime.UnixEpoch, FinishedAtUtc = DateTime.UnixEpoch };
        repository.Setup(r => r.GetBestsAsync()).ReturnsAsync(ArcadeBests.None);
        var service = new ArcadeProgressService(ArcadeCatalog.Default, repository.Object);

        (await service.GetWorldProgressAsync()).TotalStars.Should().Be(7);
        (await service.GetLevelsAsync("meadow")).Select(level => level.Level).Should().Equal(1, 2);
        (await service.GetBestsAsync()).Should().BeSameAs(ArcadeBests.None);
        (await service.RecordRunAsync(run)).Should().Equal(ArcadeEvents.ForRun(run));
        repository.Verify(r => r.RecordRunAsync(run), Times.Once);
        service.Worlds.Should().BeSameAs(ArcadeCatalog.Default.Worlds);
    }

    private static IEnumerable<string> Reached(WorldProgress progress) => progress.Worlds.Where(world => world.IsReached).Select(world => world.World.Id);

    private static List<ArcadeLevelRecord> MeadowRecords(int stars)
    {
        List<ArcadeLevelRecord> records = [];
        int level = 1;
        while (stars > 0)
        {
            int these = Math.Min(3, stars);
            records.Add(new ArcadeLevelRecord("meadow", level++, these, 1000 * these, 1, 1, DateTime.UnixEpoch));
            stars -= these;
        }

        return records;
    }
}
